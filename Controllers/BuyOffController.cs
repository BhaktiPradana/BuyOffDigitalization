using BuyOff.Models;
using BuyOff.Services;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Net;
using System.Net.Mail;
using System.Security.Claims;
using static Org.BouncyCastle.Math.EC.ECCurve;

namespace BuyOff.Controllers
{
    public class BuyOffController : Controller
    {
        private readonly string _connString;
        private readonly FtpService _ftpService;
        private readonly PdfService _pdfService;
        private readonly ILogger<BuyOffController> _logger;
        private readonly IEmailService _emailService;
        private readonly string _baseUrl;
        private readonly IConfiguration _config;
        private int GetBitValue(IFormCollection form, string key)
        {
            if (!form.ContainsKey(key)) return 0;
            var val = form[key].ToString();
            return (val == "1" || val.ToLower().Contains("true")) ? 1 : 0;
        }
        public BuyOffController(IConfiguration config, FtpService ftpService, PdfService pdfService, ILogger<BuyOffController> logger, IEmailService emailService)
        {
            _config = config;
            _connString = config.GetConnectionString("DefaultConnection");
            _ftpService = ftpService;
            _pdfService = pdfService;
            _logger = logger;
            _emailService = emailService;
            _baseUrl = config["ApplicationSettings:BaseUrl"] ?? "";
        }
        public IActionResult Index() => View();
        [Authorize]
        public async Task<IActionResult> Create()
        {
            using var db = new SqlConnection(_connString);
            var allUsers = await db.QueryAsync<User>("SELECT FullName, Role FROM Users");

            ViewBag.UserList = allUsers.Where(u => u.Role == "User").ToList();
            ViewBag.EngineerList = allUsers.Where(u => u.Role == "Engineer").ToList();
            ViewBag.ManagerList = allUsers.Where(u => u.Role == "Manager").ToList();

            return View();
        }
        [Authorize]
        public async Task<IActionResult> Edit(int id)
        {
            using var db = new SqlConnection(_connString);
            var formData = await db.QueryFirstOrDefaultAsync<BuyOffForm>(
                "SELECT * FROM BuyOffForms WHERE Id = @Id", new { Id = id });

            if (formData == null) return NotFound();
            if (formData.Status?.ToUpper() != "DRAFT")
                return BadRequest("Hanya data DRAFT yang bisa di-edit.");

            var allUsers = await db.QueryAsync<User>("SELECT FullName, Role FROM Users");
            ViewBag.UserList = allUsers.Where(u => u.Role == "User").ToList();
            ViewBag.EngineerList = allUsers.Where(u => u.Role == "Engineer").ToList();
            ViewBag.ManagerList = allUsers.Where(u => u.Role == "Manager").ToList();

            return View("Create", formData);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(IFormCollection form, string actionType)
        {
            string modelName = form["ModelName"].ToString() ?? "UnknownModel";
            string customerName = form["Customer"].ToString() ?? "Unknown";
            string status = (actionType == "submit") ? "SUBMITTED" : "DRAFT";
            var idStr = form["Id"].ToString();
            bool isUpdate = int.TryParse(idStr, out int existingId) && existingId > 0;

            var allPhotoMeta = new Dictionary<string, string>();
            var checklistFields = new[] { "Artwork", "OpeningStencil", "InspCorrect", "FrameNotWarped", "MountingOrient", "NoDamage", "NoScratch", "NoDented" };

            var photoColumnValues = new Dictionary<string, string?>();

            try
            {
                foreach (var f in checklistFields)
                {
                    var existing = form["Existing_" + f].ToList() ?? new List<string>();
                    var newFiles = Request.Form.Files.GetFiles("File_" + f);
                    var uploadedPaths = new List<string>();

                    foreach (var file in newFiles)
                    {
                        if (file.Length > 0)
                        {
                            string path = await _ftpService.UploadFile(file, modelName);
                            uploadedPaths.Add(path);
                        }
                    }

                    var combinedPaths = existing.Concat(uploadedPaths)
                                                .Where(s => !string.IsNullOrEmpty(s))
                                                .Distinct()
                                                .Take(10)
                                                .ToList();

                    allPhotoMeta[f] = string.Join(",", combinedPaths);
                    for (int i = 1; i <= 10; i++)
                    {
                        string colName = $"{f}_Photo{i}";
                        photoColumnValues[colName] = (i <= combinedPaths.Count) ? combinedPaths[i - 1] : null;
                    }
                }

                string jsonMetaData = System.Text.Json.JsonSerializer.Serialize(allPhotoMeta);

                using (var db = new SqlConnection(_connString))
                {
                    await db.OpenAsync();
                    var parameters = new DynamicParameters();
                    parameters.Add("Id", existingId);
                    parameters.Add("Customer", customerName);
                    parameters.Add("ModelName", modelName);
                    parameters.Add("Revision", form["Revision"].ToString());
                    parameters.Add("VendorName", form["VendorName"].ToString());
                    parameters.Add("VendorRefNo", form["VendorRefNo"].ToString());
                    parameters.Add("FabricationDate", form["FabricationDate"].ToString());
                    parameters.Add("ToolingType", form["ToolingType"].ToString());
                    parameters.Add("Status", status);
                    parameters.Add("CreatedBy", User.Identity?.Name ?? "System");
                    parameters.Add("StencilQualify", form["StencilQualify"].ToString());
                    parameters.Add("StencilThickness", form["StencilThickness"].ToString());
                    parameters.Add("InspectBy", form["InspectBy"].ToString());
                    parameters.Add("InspectDate", form["InspectDate"].ToString());
                    parameters.Add("VerifiedBy", form["VerifiedBy"].ToString());
                    parameters.Add("ApprovedBy", form["ApprovedBy"].ToString());
                    parameters.Add("Description", jsonMetaData);

                    foreach (var f in checklistFields)
                    {
                        parameters.Add($"Result_{f}", form[$"Result_{f}"].ToString());
                        parameters.Add($"Pass_{f}", GetBitValue(form, $"Pass_{f}"));
                        parameters.Add($"Fail_{f}", GetBitValue(form, $"Fail_{f}"));
                    }
                    for (int i = 1; i <= 5; i++)
                    {
                        parameters.Add($"Tension_{i}", form[$"Tension_{i}"].ToString());
                        parameters.Add($"Pass_Tension_{i}", GetBitValue(form, $"Pass_Tension_{i}"));
                        parameters.Add($"Fail_Tension_{i}", GetBitValue(form, $"Fail_Tension_{i}"));
                    }
                    foreach (var kvp in photoColumnValues)
                    {
                        parameters.Add(kvp.Key, kvp.Value);
                    }

                    if (isUpdate)
                    {
                        var photoUpdateSql = string.Join(", ", photoColumnValues.Keys.Select(k => $"{k}=@{k}"));

                        string updateSql = $@"
                    UPDATE BuyOffForms SET
                        Customer=@Customer, ModelName=@ModelName, Revision=@Revision, VendorName=@VendorName,
                        VendorRefNo=@VendorRefNo, FabricationDate=@FabricationDate, ToolingType=@ToolingType,
                        Status=@Status, StencilQualify=@StencilQualify, StencilThickness=@StencilThickness,
                        InspectBy=@InspectBy, InspectDate=@InspectDate, VerifiedBy=@VerifiedBy, ApprovedBy=@ApprovedBy,
                        Description=@Description,
                        Result_Artwork=@Result_Artwork, Pass_Artwork=@Pass_Artwork, Fail_Artwork=@Fail_Artwork,
                        Result_OpeningStencil=@Result_OpeningStencil, Pass_OpeningStencil=@Pass_OpeningStencil, Fail_OpeningStencil=@Fail_OpeningStencil,
                        Result_InspCorrect=@Result_InspCorrect, Pass_InspCorrect=@Pass_InspCorrect, Fail_InspCorrect=@Fail_InspCorrect,
                        Result_FrameNotWarped=@Result_FrameNotWarped, Pass_FrameNotWarped=@Pass_FrameNotWarped, Fail_FrameNotWarped=@Fail_FrameNotWarped,
                        Result_MountingOrient=@Result_MountingOrient, Pass_MountingOrient=@Pass_MountingOrient, Fail_MountingOrient=@Fail_MountingOrient,
                        Result_NoDamage=@Result_NoDamage, Pass_NoDamage=@Pass_NoDamage, Fail_NoDamage=@Fail_NoDamage,
                        Result_NoScratch=@Result_NoScratch, Pass_NoScratch=@Pass_NoScratch, Fail_NoScratch=@Fail_NoScratch,
                        Result_NoDented=@Result_NoDented, Pass_NoDented=@Pass_NoDented, Fail_NoDented=@Fail_NoDented,
                        Tension_1=@Tension_1, Pass_Tension_1=@Pass_Tension_1, Fail_Tension_1=@Fail_Tension_1,
                        Tension_2=@Tension_2, Pass_Tension_2=@Pass_Tension_2, Fail_Tension_2=@Fail_Tension_2,
                        Tension_3=@Tension_3, Pass_Tension_3=@Pass_Tension_3, Fail_Tension_3=@Fail_Tension_3,
                        Tension_4=@Tension_4, Pass_Tension_4=@Pass_Tension_4, Fail_Tension_4=@Fail_Tension_4,
                        Tension_5=@Tension_5, Pass_Tension_5=@Pass_Tension_5, Fail_Tension_5=@Fail_Tension_5,
                        {photoUpdateSql}
                    WHERE Id=@Id";

                        await db.ExecuteAsync(updateSql, parameters);
                    }
                    else
                    {
                        var photoCols = string.Join(", ", photoColumnValues.Keys);
                        var photoVals = string.Join(", ", photoColumnValues.Keys.Select(k => "@" + k));

                        string insertSql = $@"
                    INSERT INTO BuyOffForms (
                        Customer, ModelName, Revision, VendorName, VendorRefNo, FabricationDate, ToolingType,
                        Status, CreatedBy, CreatedAt, StencilQualify, StencilThickness, InspectBy, InspectDate,
                        VerifiedBy, ApprovedBy, Description, Result_Artwork, Pass_Artwork, Fail_Artwork,
                        Result_OpeningStencil, Pass_OpeningStencil, Fail_OpeningStencil,
                        Result_InspCorrect, Pass_InspCorrect, Fail_InspCorrect,
                        Result_FrameNotWarped, Pass_FrameNotWarped, Fail_FrameNotWarped,
                        Result_MountingOrient, Pass_MountingOrient, Fail_MountingOrient,
                        Result_NoDamage, Pass_NoDamage, Fail_NoDamage,
                        Result_NoScratch, Pass_NoScratch, Fail_NoScratch,
                        Result_NoDented, Pass_NoDented, Fail_NoDented,
                        Tension_1, Pass_Tension_1, Fail_Tension_1, Tension_2, Pass_Tension_2, Fail_Tension_2,
                        Tension_3, Pass_Tension_3, Fail_Tension_3, Tension_4, Pass_Tension_4, Fail_Tension_4,
                        Tension_5, Pass_Tension_5, Fail_Tension_5, {photoCols}
                    ) VALUES (
                        @Customer, @ModelName, @Revision, @VendorName, @VendorRefNo, @FabricationDate, @ToolingType,
                        @Status, @CreatedBy, GETDATE(), @StencilQualify, @StencilThickness, @InspectBy, @InspectDate,
                        @VerifiedBy, @ApprovedBy, @Description, @Result_Artwork, @Pass_Artwork, @Fail_Artwork,
                        @Result_OpeningStencil, @Pass_OpeningStencil, @Fail_OpeningStencil,
                        @Result_InspCorrect, @Pass_InspCorrect, @Fail_InspCorrect,
                        @Result_FrameNotWarped, @Pass_FrameNotWarped, @Fail_FrameNotWarped,
                        @Result_MountingOrient, @Pass_MountingOrient, @Fail_MountingOrient,
                        @Result_NoDamage, @Pass_NoDamage, @Fail_NoDamage,
                        @Result_NoScratch, @Pass_NoScratch, @Fail_NoScratch,
                        @Result_NoDented, @Pass_NoDented, @Fail_NoDented,
                        @Tension_1, @Pass_Tension_1, @Fail_Tension_1, @Tension_2, @Pass_Tension_2, @Fail_Tension_2,
                        @Tension_3, @Pass_Tension_3, @Fail_Tension_3, @Tension_4, @Pass_Tension_4, @Fail_Tension_4,
                        @Tension_5, @Pass_Tension_5, @Fail_Tension_5, {photoVals}
                    ); SELECT CAST(SCOPE_IDENTITY() as int)";

                        existingId = await db.QuerySingleAsync<int>(insertSql, parameters);
                    }

                    if (status == "SUBMITTED")
                    {
                        string initialStatus = "PENDING_ENGINEER";
                        await db.ExecuteAsync("UPDATE BuyOffForms SET Status = @Status WHERE Id = @Id", new { Status = initialStatus, Id = existingId });
                        await LogApprovalAsync(existingId, "SUBMITTED", "Waiting for Level 1 (Engineer)");

                        var firstApprover = form["VerifiedBy"].ToString();
                        if (!string.IsNullOrEmpty(firstApprover))
                        {
                            var user = await db.QueryFirstOrDefaultAsync<dynamic>("SELECT Email, FullName FROM Users WHERE FullName = @iden OR EmployeeBadgeNumber = @iden", new { iden = firstApprover });
                            if (user != null && !string.IsNullOrEmpty((string)user.Email))
                            {
                                await _emailService.SendEmailAsync(new[] { (string)user.Email }, $"[ACTION REQUIRED] Level 1 Stencil Approval: {modelName}", GetPendingApprovalTemplate(new BuyOffForm { ModelName = modelName, Customer = customerName }, existingId, (string)user.FullName));
                            }
                        }
                    }
                }
                return RedirectToAction("Index", "Home");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Save Error for Model: {ModelName}", modelName);
                return BadRequest($"Gagal menyimpan data. Detail: {ex.Message}");
            }
        }
        [Authorize]
        public async Task<IActionResult> Details(int id)
        {
            using var db = new SqlConnection(_connString);
            string sql = @"
            SELECT f.*, u.FullName AS CreatedByFullName
            FROM BuyOffForms f
            LEFT JOIN Users u ON f.CreatedBy = u.EmployeeBadgeNumber
            WHERE f.Id = @Id";

            var formData = await db.QueryFirstOrDefaultAsync<BuyOffForm>(sql, new { Id = id });

            if (formData == null) return NotFound();

            return View(formData);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int formId)
        {
            using var db = new SqlConnection(_connString);
            var role = User.FindFirstValue(ClaimTypes.Role) ?? "";
            var fullName = User.FindFirst("FullName")?.Value ?? User.Identity?.Name;

            var currentForm = await db.QueryFirstOrDefaultAsync<dynamic>(
                "SELECT Status, VerifiedBy, ApprovedBy, CreatedBy, ModelName, Customer FROM BuyOffForms WHERE Id = @Id",
                new { Id = formId });

            if (currentForm == null) return NotFound();

            string nextStatus = currentForm.Status;
            string updateCol = "";
            if (User.IsInRole("Engineer") && currentForm.Status == "PENDING_ENGINEER")
            {
                updateCol = "EngineerAppDate = GETDATE(), VerifiedDate = GETDATE(), VerifiedBy = @name";
                nextStatus = "PENDING_MANAGER";
            }
            else if (User.IsInRole("Manager") && currentForm.Status == "PENDING_MANAGER")
            {
                updateCol = "ManagerAppDate = GETDATE(), ApprovedDate = GETDATE(), ApprovedBy = @name";
                nextStatus = "APPROVED";
            }
            else
            {
                return BadRequest("Bukan giliran Anda untuk melakukan approval atau status tidak sesuai.");
            }
            await db.ExecuteAsync($@"UPDATE BuyOffForms SET {updateCol}, Status = @Status WHERE Id = @Id",
                new { Id = formId, name = fullName, Status = nextStatus });
            await LogApprovalAsync(formId, "APPROVED_BY_" + role.ToUpper(), $"Approved by {fullName}. Next Status: {nextStatus}");
            if (nextStatus == "PENDING_MANAGER")
            {
                var managerName = (string)currentForm.ApprovedBy;
                var managerUser = await db.QueryFirstOrDefaultAsync<dynamic>(
                    "SELECT Email, FullName FROM Users WHERE FullName = @iden OR EmployeeBadgeNumber = @iden", new { iden = managerName });

                if (managerUser != null)
                {
                    await _emailService.SendEmailAsync(new[] { (string)managerUser.Email },
                        $"[ACTION REQUIRED] Level 2 Stencil Approval: {currentForm.ModelName}",
                        GetPendingApprovalTemplate(new BuyOffForm { ModelName = currentForm.ModelName, Customer = currentForm.Customer }, formId, (string)managerUser.FullName));
                }
            }
            else if (nextStatus == "APPROVED")
            {
                var creatorEmail = await db.QueryFirstOrDefaultAsync<string>(
                    "SELECT Email FROM Users WHERE EmployeeBadgeNumber = @Badge OR FullName = @Badge",
                    new { Badge = (string)currentForm.CreatedBy });

                if (!string.IsNullOrEmpty(creatorEmail))
                {
                    var formData = await db.QueryFirstOrDefaultAsync<BuyOffForm>("SELECT * FROM BuyOffForms WHERE Id = @Id", new { Id = formId });
                    byte[] pdfBytes = _pdfService.GenerateBuyOffPdf(formData);
                    using var stream = new MemoryStream(pdfBytes);
                    var attachments = new List<Attachment> { new Attachment(stream, $"BuyOff_Report_{formData.ModelName}.pdf", "application/pdf") };
                    await _emailService.SendEmailAsync(new[] { creatorEmail }, $"[APPROVED] Stencil Buy-Off Complete: {formData.ModelName}", GetApprovedEmailTemplate(formData), attachments);
                }
            }

            return RedirectToAction("Index", "Home");
        }
        private string GetPendingApprovalTemplate(BuyOffForm form, int id, string recipientName)
        {
            string detailUrl = $"{_baseUrl}/BuyOff/Details/{id}";
            string loginUrl = $"{_baseUrl}/Account/Login";

            return $@"
                <div style='font-family: ""Segoe UI"", Helvetica, Arial, sans-serif; background-color: #f4f7f9; padding: 40px 20px;'>
                    <div style='max-width: 600px; margin: auto; background: white; border-radius: 12px; box-shadow: 0 8px 20px rgba(0,0,0,0.08); overflow: hidden; border: 1px solid #e1e8ed;'>
                        <div style='background: linear-gradient(135deg, #1a3a5f 0%, #2c5282 100%); padding: 30px; text-align: center; color: white;'>
                            <h2 style='margin: 0; letter-spacing: 1px; font-weight: 600;'>Permohonan Approval Berjenjang</h2>
                            <p style='margin: 5px 0 0 0; opacity: 0.8; font-size: 14px;'>Sistem Management Buy-Off Tooling</p>
                        </div>
                        <div style='padding: 30px; color: #2d3748; line-height: 1.6;'>
                            <p style='font-size: 16px;'>Yth. <strong>{recipientName}</strong>,</p>
                            <p>Terdapat dokumen inspeksi yang memerlukan persetujuan Anda sesuai dengan urutan jenjang approval.</p>

                            <div style='background: #f8fafc; border-radius: 8px; padding: 20px; margin: 25px 0; border: 1px solid #edf2f7;'>
                                <table style='width: 100%; font-size: 14px;'>
                                    <tr><td style='color: #718096; width: 100px;'>Model</td><td style='font-weight: 600;'>: {form.ModelName}</td></tr>
                                    <tr><td style='color: #718096;'>Customer</td><td style='font-weight: 600;'>: {form.Customer}</td></tr>
                                </table>
                            </div>

                            <div style='text-align: center; margin-top: 40px;'>
                                <a href='{detailUrl}' style='background-color: #2b6cb0; color: white; padding: 14px 28px; text-decoration: none; border-radius: 6px; font-weight: bold; display: inline-block;'>Proses Approval</a>
                            </div>
                        </div>
                    </div>
                </div>";
        }
private string GetApprovedEmailTemplate(BuyOffForm form)
        {
            return $@"
                <div style='font-family: Segoe UI, Tahoma, Geneva, Verdana, sans-serif; max-width: 600px; margin: auto; border: 1px solid #e0e0e0; border-radius: 8px; overflow: hidden;'>
                    <div style='background-color: #28a745; color: white; padding: 20px; text-align: center;'>
                        <h2 style='margin: 0;'>Request Approved</h2>
                        <p style='margin: 5px 0 0 0;'>Tooling Buy-Off System</p>
                    </div>
                    <div style='padding: 20px; color: #333; line-height: 1.6;'>
                        <p>Dear User,</p>
                        <p>Congratulations! Your tooling buy-off request for <strong>{form.ModelName}</strong> has been <strong>fully approved</strong>.</p>
                        <div style='background-color: #f9f9f9; padding: 15px; border-radius: 5px; border-left: 4px solid #28a745;'>
                            <p style='margin: 0;'>The official inspection report has been generated and is attached to this email as a PDF document.</p>
                        </div>
                        <p>You may now proceed with the next step of the production process.</p>
                        <p style='margin-top: 20px;'>Warm Regards,<br><strong>Automotive Division - Improvement Team</strong></p>
                    </div>
                </div>";
        }
        [Authorize]
        public async Task<IActionResult> Preview(int id)
        {
            using var db = new SqlConnection(_connString);
            var formData = await db.QueryFirstOrDefaultAsync<BuyOffForm>(
                "SELECT * FROM BuyOffForms WHERE Id = @Id", new { Id = id });

            if (formData == null) return NotFound();

            try
            {
                byte[] pdfBytes = _pdfService.GenerateBuyOffPdf(formData);

                return File(pdfBytes, "application/pdf");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating PDF preview");
                return BadRequest("Gagal menghasilkan preview PDF: " + ex.Message);
            }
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
        private async Task LogApprovalAsync(int formId, string status, string comment = null)
        {
            using var db = new SqlConnection(_connString);
            string sql = @"INSERT INTO ApprovalLogs (FormId, ApproverBadge, Status, Comment, ActionDate)
                   VALUES (@FormId, @ApproverBadge, @Status, @Comment, GETDATE())";

            await db.ExecuteAsync(sql, new
            {
                FormId = formId,
                ApproverBadge = User.Identity?.Name ?? "System",
                Status = status,
                Comment = comment,

            });
        }
        [HttpPost]
        [Authorize]
        public async Task<IActionResult> Delete(int id)
        {
            if (User.IsInRole("Manager") || User.IsInRole("Engineer"))
            {
                return Forbid();
            }
            try
            {
                using var db = new SqlConnection(_connString);
                var form = await db.QueryFirstOrDefaultAsync<BuyOffForm>("SELECT * FROM BuyOffForms WHERE Id = @Id", new { Id = id });

                if (form == null) return NotFound();
                if (form.CreatedBy != User.Identity.Name) return Forbid();

                await db.ExecuteAsync("DELETE FROM BuyOffForms WHERE Id = @Id", new { Id = id });
                await db.ExecuteAsync("DELETE FROM ApprovalLogs WHERE FormId = @Id", new { Id = id });

                return RedirectToAction("Index", "Home");
            }
            catch (Exception ex)
            {
                return BadRequest("Gagal menghapus data: " + ex.Message);
            }
        }
    }
}
