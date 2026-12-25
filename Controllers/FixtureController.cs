using BuyOff.Models;
using BuyOff.Services;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Net;
using System.Net.Mail;
using System.Security.Claims;

namespace BuyOff.Controllers
{
    public class FixtureController : Controller
    {
        private readonly string _connString;
        private readonly FtpService _ftpService;
        private readonly ILogger<FixtureController> _logger;
        private readonly IConfiguration _config;
        private readonly IEmailService _emailService;
        private readonly string _baseUrl;

        public FixtureController(IConfiguration config, FtpService ftpService, ILogger<FixtureController> logger, IEmailService emailService)
        {
            _config = config;
            _connString = config.GetConnectionString("DefaultConnection");
            _ftpService = ftpService;
            _logger = logger;
            _emailService = emailService;
            _baseUrl = config["ApplicationSettings:BaseUrl"] ?? "";
        }
        private bool IsCheckedValue(IFormCollection form, string fieldName)
        {
            if (!form.ContainsKey(fieldName)) return false;

            var value = form[fieldName].ToString().ToLower();
            return value.Contains("true") || value == "1";
        }
        [Authorize]
        public async Task<IActionResult> Create()
        {
            using var db = new SqlConnection(_connString);
            var allUsers = await db.QueryAsync<User>("SELECT FullName, Role FROM Users");

            ViewBag.ManagerList = allUsers.Where(u => u.Role == "Manager").ToList();
            ViewBag.QAList = allUsers.Where(u => u.Role == "QA").ToList();
            ViewBag.EHSList = allUsers.Where(u => u.Role == "EHS").ToList();

            var model = new FixtureBuyOffForm
            {
                Originator = User.FindFirst("FullName")?.Value ?? User.Identity?.Name,
                Date = DateTime.Now
            };

            return View(model);
        }
        [Authorize]
        public async Task<IActionResult> Edit(int id)
        {
            using var db = new SqlConnection(_connString);
            var formData = await db.QueryFirstOrDefaultAsync<FixtureBuyOffForm>(
                "SELECT * FROM FixtureBuyOffForms WHERE Id = @Id", new { Id = id });

            if (formData == null) return NotFound();

            if (formData.Status != "DRAFT") return BadRequest("Hanya data berstatus DRAFT yang dapat diedit.");

            var allUsers = await db.QueryAsync<User>("SELECT FullName, Role FROM Users");
            ViewBag.ManagerList = allUsers.Where(u => u.Role == "Manager").ToList();
            ViewBag.QAList = allUsers.Where(u => u.Role == "QA").ToList();
            ViewBag.EHSList = allUsers.Where(u => u.Role == "EHS").ToList();

            return View("Create", formData);
        }
        [HttpPost]
        [Authorize]
        public async Task<IActionResult> Delete(int id)
        {
            if (User.IsInRole("Manager") || User.IsInRole("EHS") || User.IsInRole("QA"))
            {
                return Forbid();
            }
            try
            {
                using var db = new SqlConnection(_connString);
                var formData = await db.QueryFirstOrDefaultAsync<FixtureBuyOffForm>(
                    "SELECT * FROM FixtureBuyOffForms WHERE Id = @Id", new { Id = id });
                if (formData == null) return NotFound();
                var allPhotoPaths = new List<string>();

                void AddToPaths(string paths)
                {
                    if (!string.IsNullOrEmpty(paths))
                        allPhotoPaths.AddRange(paths.Split(',', StringSplitOptions.RemoveEmptyEntries));
                }

                AddToPaths(formData.PhotoWorkmanship);
                AddToPaths(formData.PhotoSpecialCriteria);
                AddToPaths(formData.PhotoTestResult);
                AddToPaths(formData.PhotoOutstandingIssues);
                AddToPaths(formData.PhotoConditional);
                AddToPaths(formData.PhotoDocument);

                foreach (var path in allPhotoPaths.Distinct())
                {
                    await _ftpService.DeleteFile(path.Trim());
                }
                await db.ExecuteAsync("DELETE FROM ApprovalLogs WHERE FormId = @Id", new { Id = id });
                await db.ExecuteAsync("DELETE FROM FixtureBuyOffForms WHERE Id = @Id", new { Id = id });

                TempData["Success"] = "Fixture and attachments deleted successfully.";
                return RedirectToAction("ToolingList", "Home");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting Fixture record");
                return BadRequest("Gagal menghapus data: " + ex.Message);
            }
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(IFormCollection form, string actionType)
        {
            string serialNumber = form["SerialNumber"].ToString() ?? "UnknownSN";
            string originator = form["Originator"].ToString() ?? User.Identity?.Name;
            string status = (actionType == "submit") ? "SUBMITTED" : "DRAFT";
            int? existingId = int.TryParse(form["Id"], out int idVal) && idVal > 0 ? idVal : null;

            var photoFields = new[] { "Workmanship", "SpecialCriteria", "TestResult", "OutstandingIssues", "Conditional", "Document" };

            string fixtureDescForEmail = form["FixtureDescription"].ToString();
            string vendorForEmail = form["Vendor"].ToString();

            try
            {
                var processedPhotos = new Dictionary<string, string>();
                var photoColumnValues = new Dictionary<string, string?>();

                foreach (var field in photoFields)
                {
                    var existingStr = form["ExistingPhoto_" + field].ToString();
                    var existingPaths = string.IsNullOrEmpty(existingStr)
                        ? new List<string>()
                        : existingStr.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).ToList();

                    var newFiles = Request.Form.Files.GetFiles("File_" + field);
                    var uploadedPaths = new List<string>();

                    foreach (var file in newFiles)
                    {
                        if (file.Length > 0)
                        {
                            string path = await _ftpService.UploadFile(file, serialNumber);
                            uploadedPaths.Add(path);
                        }
                    }

                    var combined = existingPaths.Concat(uploadedPaths).Distinct().Take(10).ToList();
                    processedPhotos[field] = string.Join(",", combined);
                    for (int i = 1; i <= 10; i++)
                    {
                        string colName = $"{field}_Photo{i}";
                        photoColumnValues[colName] = (i <= combined.Count) ? combined[i - 1] : null;
                    }
                }

                string jsonMetaData = System.Text.Json.JsonSerializer.Serialize(processedPhotos);
                string esdVal = form["ESDStatus"].ToString();
                string rohsVal = form["RoHSStatus"].ToString();
                bool calculatedCompliance = (esdVal != "No" && rohsVal != "No");

                using (var db = new SqlConnection(_connString))
                {
                    await db.OpenAsync();
                    var parameters = new DynamicParameters();
                    parameters.Add("Id", existingId);
                    parameters.Add("Originator", originator);
                    parameters.Add("Date", DateTime.TryParse(form["Date"], out DateTime dt) ? dt : DateTime.Now);
                    parameters.Add("FixtureDescription", fixtureDescForEmail);
                    parameters.Add("SerialNumber", serialNumber);
                    parameters.Add("Vendor", vendorForEmail);
                    parameters.Add("Status", status);
                    parameters.Add("Description", jsonMetaData);
                    parameters.Add("GeneralRemarks", form["GeneralRemarks"].ToString());
                    parameters.Add("ManagerApprover", form["ManagerApprover"].ToString());
                    parameters.Add("QAApprover", form["QAApprover"].ToString());
                    parameters.Add("EHSApprover", form["EHSApprover"].ToString());

                    parameters.Add("CompliantWorkmanship", form["CompliantWorkmanship"].ToString() == "Yes");
                    parameters.Add("RemarksWorkmanship", form["RemarksWorkmanship"].ToString());
                    parameters.Add("PhotoWorkmanship", processedPhotos["Workmanship"]);
                    parameters.Add("CompliantSpecialCriteria", calculatedCompliance);
                    parameters.Add("RemarksSpecialCriteria", form["RemarksSpecialCriteria"].ToString());
                    parameters.Add("ESDStatus", esdVal);
                    parameters.Add("RoHSStatus", rohsVal);
                    parameters.Add("PhotoSpecialCriteria", processedPhotos["SpecialCriteria"]);
                    parameters.Add("SampleSize", int.TryParse(form["SampleSize"], out int ss) ? ss : 0);
                    parameters.Add("TestResultsData", form["TestResultsData"].ToString());
                    parameters.Add("PhotoTestResult", processedPhotos["TestResult"]);
                    parameters.Add("OutstandingIssuesData", form["OutstandingIssuesData"].ToString());
                    parameters.Add("PhotoOutstandingIssues", processedPhotos["OutstandingIssues"]);
                    parameters.Add("IsConditionalBuyOff", form["IsConditionalBuyOff"].ToString() == "Yes");
                    parameters.Add("PhotoConditional", processedPhotos["Conditional"]);
                    parameters.Add("PhotoDocument", processedPhotos["Document"]);
                    parameters.Add("Doc_ControlPlan", IsCheckedValue(form, "Doc_ControlPlan"));
                    parameters.Add("Doc_PFMEA", IsCheckedValue(form, "Doc_PFMEA"));
                    parameters.Add("Doc_MAI", IsCheckedValue(form, "Doc_MAI"));
                    parameters.Add("Doc_WI", IsCheckedValue(form, "Doc_WI"));
                    parameters.Add("Doc_Others", IsCheckedValue(form, "Doc_Others"));
                    foreach (var kvp in photoColumnValues) parameters.Add(kvp.Key, kvp.Value);

                    if (existingId.HasValue)
                    {
                        var photoUpdateSql = string.Join(", ", photoColumnValues.Keys.Select(k => $"{k}=@{k}"));
                        string updateSql = $@"
                    UPDATE FixtureBuyOffForms SET
                        Date = @Date, FixtureDescription = @FixtureDescription, SerialNumber = @SerialNumber,
                        Vendor = @Vendor, Status = @Status, Description = @Description,
                        CompliantWorkmanship = @CompliantWorkmanship, RemarksWorkmanship = @RemarksWorkmanship, PhotoWorkmanship = @PhotoWorkmanship,
                        CompliantSpecialCriteria = @CompliantSpecialCriteria, RemarksSpecialCriteria = @RemarksSpecialCriteria,
                        ESDStatus = @ESDStatus, RoHSStatus = @RoHSStatus, PhotoSpecialCriteria = @PhotoSpecialCriteria,
                        SampleSize = @SampleSize, TestResultsData = @TestResultsData, PhotoTestResult = @PhotoTestResult,
                        OutstandingIssuesData = @OutstandingIssuesData, PhotoOutstandingIssues = @PhotoOutstandingIssues,
                        IsConditionalBuyOff = @IsConditionalBuyOff, PhotoConditional = @PhotoConditional,
                        Doc_ControlPlan = @Doc_ControlPlan, Doc_PFMEA = @Doc_PFMEA, Doc_MAI = @Doc_MAI,
                        Doc_WI = @Doc_WI, Doc_Others = @Doc_Others, PhotoDocument = @PhotoDocument,
                        GeneralRemarks = @GeneralRemarks, ManagerApprover = @ManagerApprover,
                        QAApprover = @QAApprover, EHSApprover = @EHSApprover,
                        {photoUpdateSql}
                    WHERE Id = @Id";
                        await db.ExecuteAsync(updateSql, parameters);
                    }
                    else
                    {
                        var photoCols = string.Join(", ", photoColumnValues.Keys);
                        var photoVals = string.Join(", ", photoColumnValues.Keys.Select(k => "@" + k));
                        string insertSql = $@"
                    INSERT INTO FixtureBuyOffForms (
                        Originator, Date, FixtureDescription, SerialNumber, Vendor, Status, Description,
                        CompliantWorkmanship, RemarksWorkmanship, PhotoWorkmanship,
                        CompliantSpecialCriteria, RemarksSpecialCriteria, ESDStatus, RoHSStatus, PhotoSpecialCriteria,
                        SampleSize, TestResultsData, PhotoTestResult,
                        OutstandingIssuesData, PhotoOutstandingIssues,
                        IsConditionalBuyOff, PhotoConditional,
                        Doc_ControlPlan, Doc_PFMEA, Doc_MAI, Doc_WI, Doc_Others, PhotoDocument,
                        GeneralRemarks, ManagerApprover, QAApprover, EHSApprover, CreatedAt,
                        {photoCols}
                    ) VALUES (
                        @Originator, @Date, @FixtureDescription, @SerialNumber, @Vendor, @Status, @Description,
                        @CompliantWorkmanship, @RemarksWorkmanship, @PhotoWorkmanship,
                        @CompliantSpecialCriteria, @RemarksSpecialCriteria, @ESDStatus, @RoHSStatus, @PhotoSpecialCriteria,
                        @SampleSize, @TestResultsData, @PhotoTestResult,
                        @OutstandingIssuesData, @PhotoOutstandingIssues,
                        @IsConditionalBuyOff, @PhotoConditional,
                        @Doc_ControlPlan, @Doc_PFMEA, @Doc_MAI, @Doc_WI, @Doc_Others, @PhotoDocument,
                        @GeneralRemarks, @ManagerApprover, @QAApprover, @EHSApprover, GETDATE(),
                        {photoVals}
                    ); SELECT CAST(SCOPE_IDENTITY() as int);";
                        existingId = await db.QuerySingleAsync<int>(insertSql, parameters);
                    }
                }
                if (status == "SUBMITTED" && existingId.HasValue)
                {
                    int finalId = existingId.Value;
                    await LogApprovalAsync(finalId, "SUBMITTED", $"Fixture submitted for parallel approval");

                    var targets = new[] {
                new { Iden = form["QAApprover"].ToString(), Role = "QA" },
                new { Iden = form["ManagerApprover"].ToString(), Role = "Manager" },
                new { Iden = form["EHSApprover"].ToString(), Role = "EHS" }
            }.Where(t => !string.IsNullOrEmpty(t.Iden)).ToList();

                    foreach (var target in targets)
                    {
                        using (var db = new SqlConnection(_connString))
                        {
                            var approver = await db.QueryFirstOrDefaultAsync<User>(
                                "SELECT Email, FullName FROM Users WHERE FullName = @Iden OR EmployeeBadgeNumber = @Iden",
                                new { target.Iden });

                            if (approver != null && !string.IsNullOrEmpty(approver.Email))
                            {
                                var emailForm = new FixtureBuyOffForm
                                {
                                    SerialNumber = serialNumber,
                                    FixtureDescription = fixtureDescForEmail,
                                    Originator = originator,
                                    Vendor = vendorForEmail
                                };

                                await _emailService.SendEmailAsync(
                                    new[] { approver.Email },
                                    $"[ACTION REQUIRED] Fixture Approval ({target.Role}): {serialNumber}",
                                    GetFixturePendingTemplate(emailForm, finalId, target.Role, approver.FullName)
                                );
                            }
                        }
                    }
                }

                return RedirectToAction("AllList", "Home");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving Fixture SN: {SN}", serialNumber);
                return BadRequest("Gagal menyimpan data. Detail: " + ex.Message);
            }
        }
        [Authorize]
        public async Task<IActionResult> List()
        {
            using var db = new SqlConnection(_connString);
            var list = await db.QueryAsync<FixtureBuyOffForm>("SELECT * FROM FixtureBuyOffForms ORDER BY CreatedAt DESC");
            return View(list);
        }
        [Authorize]
        public async Task<IActionResult> Details(int id)
        {
            using var db = new SqlConnection(_connString);
            var formData = await db.QueryFirstOrDefaultAsync<FixtureBuyOffForm>(
                "SELECT * FROM FixtureBuyOffForms WHERE Id = @Id", new { Id = id });

            if (formData == null) return NotFound();

            return View(formData);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int formId)
        {
            using var db = new SqlConnection(_connString);
            var currentRole = User.FindFirstValue(ClaimTypes.Role);
            var fullName = User.FindFirst("FullName")?.Value;

            string updateColumn = currentRole switch
            {
                "QA" => "QAAppDate",
                "Manager" => "ManagerAppDate",
                "EHS" => "EHSAppDate",
                _ => null
            };

            if (updateColumn == null) return Forbid();
            await db.ExecuteAsync($@"UPDATE FixtureBuyOffForms SET {updateColumn} = GETDATE() WHERE Id = @Id", new { Id = formId });

            var check = await db.QueryFirstOrDefaultAsync<dynamic>(@"
        SELECT QAAppDate, ManagerAppDate, EHSAppDate, Originator, SerialNumber, FixtureDescription
        FROM FixtureBuyOffForms WHERE Id = @Id", new { Id = formId });

            List<string> pendingRoles = new List<string>();
            if (check.QAAppDate == null) pendingRoles.Add("QA");
            if (check.ManagerAppDate == null) pendingRoles.Add("MANAGER");
            if (check.EHSAppDate == null) pendingRoles.Add("EHS");
            string nextStatus = pendingRoles.Count == 0 ? "APPROVED" : "PENDING_" + string.Join("_", pendingRoles);

            await db.ExecuteAsync("UPDATE FixtureBuyOffForms SET Status = @Status WHERE Id = @Id", new { Status = nextStatus, Id = formId });
            await LogApprovalAsync(formId, currentRole.ToUpper(), $"Approved by {fullName}. Status now: {nextStatus}");

            if (nextStatus == "APPROVED")
            {
                var creatorEmail = await db.QueryFirstOrDefaultAsync<string>(
                    "SELECT Email FROM Users WHERE FullName = @Name OR EmployeeBadgeNumber = @Name",
                    new { Name = (string)check.Originator });

                if (!string.IsNullOrEmpty(creatorEmail))
                {

                    var formData = await db.QueryFirstOrDefaultAsync<FixtureBuyOffForm>("SELECT * FROM FixtureBuyOffForms WHERE Id = @Id", new { Id = formId });
                    var fixturePdfService = new FixturePdfService(_config);
                    byte[] pdfBytes = fixturePdfService.GenerateFixtureBuyOffPdf(formData);

                    using var stream = new MemoryStream(pdfBytes);
                    var attachments = new List<Attachment> {
                new Attachment(stream, $"Fixture_Report_{check.SerialNumber}.pdf", "application/pdf")
            };

                    string body = GetFixtureApprovedTemplate(formData);
                    await _emailService.SendEmailAsync(new[] { creatorEmail }, $"[APPROVED] Fixture Buy-Off Complete: {check.SerialNumber}", body, attachments);
                }
            }

            TempData["Success"] = $"Verified as {currentRole}.";
            return RedirectToAction("PendingApprovals", "Home");
        }
        private string GetFixturePendingTemplate(FixtureBuyOffForm form, int id, string role, string recipientName)
        {
            string detailUrl = $"{_baseUrl}/Fixture/Details/{id}";
            return $@"
            <div style='font-family: ""Segoe UI"", Tahoma, Geneva, Verdana, sans-serif; padding: 40px 20px; background-color: #f4f7fa;'>
                <div style='max-width: 600px; margin: auto; background: white; border-radius: 12px; box-shadow: 0 10px 25px rgba(0,0,0,0.05); overflow: hidden; border: 1px solid #e1e8f0;'>
                    <div style='background: linear-gradient(135deg, #1a73e8 0%, #1557b0 100%); padding: 35px; text-align: center; color: white;'>
                        <div style='background: rgba(255,255,255,0.2); width: 60px; height: 60px; border-radius: 50%; margin: 0 auto 15px; display: flex; align-items: center; justify-content: center;'>
                            <span style='font-size: 30px;'>📋</span>
                        </div>
                        <h2 style='margin: 0; font-size: 24px; font-weight: 600; letter-spacing: 0.5px;'>Fixture Approval Required</h2>
                        <p style='margin: 5px 0 0 0; opacity: 0.9; font-size: 15px;'>Assignee Role: <span style='font-weight: bold; color: #fff;'>{role}</span></p>
                    </div>
                    <div style='padding: 40px; color: #2d3748; line-height: 1.6;'>
                        <p style='font-size: 16px; margin-bottom: 20px;'>Dear <strong>{recipientName}</strong>,</p>
                        <p>A new <b>Fixture Buy-Off Form</b> has been submitted by <strong>{form.Originator}</strong> and requires your technical evaluation and approval to proceed.</p>

                        <div style='background: #f8fafc; border-radius: 10px; padding: 25px; margin: 30px 0; border: 1px solid #edf2f7;'>
                            <h4 style='margin: 0 0 15px 0; color: #4a5568; font-size: 14px; text-transform: uppercase; letter-spacing: 1px;'>Item Specifications</h4>
                            <table style='width: 100%; font-size: 15px; border-collapse: collapse;'>
                                <tr>
                                    <td style='color: #718096; padding: 8px 0; border-bottom: 1px solid #edf2f7;'>Serial Number</td>
                                    <td style='font-weight: 600; padding: 8px 0; border-bottom: 1px solid #edf2f7; text-align: right;'>{form.SerialNumber}</td>
                                </tr>
                                <tr>
                                    <td style='color: #718096; padding: 8px 0; border-bottom: 1px solid #edf2f7;'>Description</td>
                                    <td style='font-weight: 600; padding: 8px 0; border-bottom: 1px solid #edf2f7; text-align: right;'>{form.FixtureDescription}</td>
                                </tr>
                                <tr>
                                    <td style='color: #718096; padding: 8px 0;'>Vendor</td>
                                    <td style='font-weight: 600; padding: 8px 0; text-align: right;'>{form.Vendor}</td>
                                </tr>
                            </table>
                        </div>

                        <div style='text-align: center; margin: 40px 0 20px;'>
                            <a href='{detailUrl}' style='background-color: #1a73e8; color: white; padding: 16px 35px; text-decoration: none; border-radius: 8px; font-weight: bold; display: inline-block; box-shadow: 0 4px 6px rgba(26, 115, 232, 0.2); transition: all 0.3s ease;'>Review and Authorize</a>
                        </div>
                    </div>
                    <div style='background: #f8fafc; padding: 20px; text-align: center; border-top: 1px solid #edf2f7;'>
                        <p style='margin: 0; font-size: 12px; color: #a0aec0;'>OSI Electronics Batam • Tooling Buy-Off Automated System</p>
                    </div>
                </div>
            </div>";
        }

        private string GetFixtureApprovedTemplate(FixtureBuyOffForm form)
        {
            return $@"
                <div style='font-family: Segoe UI, Arial, sans-serif; background-color: #f0f2f5; padding: 20px;'>
                    <div style='max-width: 600px; margin: auto; background: #ffffff; border-radius: 8px; box-shadow: 0 2px 10px rgba(0,0,0,0.1); overflow: hidden;'>
                        <div style='background: #28a745; padding: 25px; text-align: center; color: white;'>
                            <h2 style='margin: 0; font-size: 22px;'>Fixture Fully Approved</h2>
                            <p style='margin: 5px 0 0 0; opacity: 0.8;'>Ready for Production Use</p>
                        </div>
                        <div style='padding: 30px; color: #333;'>
                            <p>Hello {form.Originator},</p>
                            <p>We are pleased to inform you that your fixture with SN: <strong>{form.SerialNumber}</strong> has passed all approval stages (QA, Manager, and EHS).</p>
                            <div style='background: #e9f7ef; border-left: 4px solid #28a745; padding: 15px; margin: 20px 0;'>
                                <p style='margin: 0; color: #155724;'><strong>Action:</strong> You can now download the official report and proceed with production.</p>
                            </div>
                            <p>Please find the attached PDF report for your records.</p>
                        </div>
                        <div style='background: #f1f3f5; padding: 15px; text-align: center; font-size: 11px; color: #999;'>
                            OSI Electronics - Manufacturing Solution
                        </div>
                    </div>
                </div>";
        }

        private async Task LogApprovalAsync(int formId, string status, string comment)
        {
            using var db = new SqlConnection(_connString);

            string sql = @"INSERT INTO ApprovalLogs (FormId, ApproverBadge, Status, Comment, ActionDate)
                   VALUES (@FormId, @ApproverBadge, @Status, @Comment, GETDATE())";

            await db.ExecuteAsync(sql, new
            {
                FormId = formId,
                ApproverBadge = User.Identity?.Name ?? "System",
                Status = "FIXTURE_" + status,
                Comment = comment
            });
        }
        [Authorize]
        public async Task<IActionResult> DownloadPdf(int id)
        {
            using var db = new SqlConnection(_connString);
            var formData = await db.QueryFirstOrDefaultAsync<FixtureBuyOffForm>(
                "SELECT * FROM FixtureBuyOffForms WHERE Id = @Id", new { Id = id });

            if (formData == null) return NotFound();

            var pdfService = new FixturePdfService(_config);
            byte[] pdfBytes = pdfService.GenerateFixtureBuyOffPdf(formData);

            return File(pdfBytes, "application/pdf", $"FixtureBuyOff_{formData.SerialNumber}.pdf");
        }
        [Authorize]
        public async Task<IActionResult> GetImage(string fileName)
        {
            try
            {
                var settings = _config.GetSection("FtpSettings");
                string ftpUrl = $"{settings["Server"]}{settings["BasePath"]}{fileName}";

                FtpWebRequest request = (FtpWebRequest)WebRequest.Create(ftpUrl);
                request.Method = WebRequestMethods.Ftp.DownloadFile;
                request.Credentials = new NetworkCredential(settings["Username"], settings["Password"]);

                using var response = (FtpWebResponse)await request.GetResponseAsync();
                using var stream = response.GetResponseStream();
                var ms = new MemoryStream();
                await stream.CopyToAsync(ms);
                return File(ms.ToArray(), "image/jpeg");
            }
            catch
            {
                return NotFound();
            }
        }
    }
}
