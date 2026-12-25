using BuyOff.Models;
    using Dapper;
    using Microsoft.Data.SqlClient;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.AspNetCore.Authorization;
    using System.Security.Claims;

    namespace BuyOff.Controllers
    {
        [Authorize]
        public class HomeController : Controller
        {
            private readonly string _connString;

            public HomeController(IConfiguration config)
            {
                _connString = config.GetConnectionString("DefaultConnection");
            }

            public IActionResult Index() => RedirectToAction("AllList");
        private string GetUnifiedQuery(string filter = "")
        {
            return $@"
            SELECT * FROM (

                SELECT
                    Id,
                    Customer,
                    ModelName,
                    ToolingName,
                    CreatedBy,
                    CreatedAt,
                    Status,
                    'Stencil' as ToolingType,
                    Revision,
                    VerifiedBy as EngineerApprover, EngineerAppDate,
                    ApprovedBy as ManagerApprover, ManagerAppDate,
                    NULL as QAApprover, NULL as QAAppDate,
                    NULL as EHSApprover, NULL as EHSAppDate
                FROM BuyOffForms

                UNION ALL

                SELECT
                    Id,
                    Vendor as Customer,
                    FixtureDescription as ModelName,
                    SerialNumber as ToolingName,
                    Originator as CreatedBy,
                    CreatedAt,
                    Status,
                    'Fixture' as ToolingType,
                    NULL as Revision,
                    NULL as EngineerApprover, NULL as EngineerAppDate,
                    ManagerApprover, ManagerAppDate,
                    QAApprover, QAAppDate,
                    EHSApprover, EHSAppDate
                FROM FixtureBuyOffForms
            ) AS UnifiedTable
            {filter}";
        }
        [AllowAnonymous]
            public IActionResult Error()
            {
                return View();
            }

        public async Task<IActionResult> AllList()
            {
                using var db = new SqlConnection(_connString);
                var badge = User.Identity?.Name;
                var fullName = User.FindFirst("FullName")?.Value;
                var role = User.FindFirstValue(ClaimTypes.Role);

                string filter = "";
                var parameters = new DynamicParameters();
                if (role == "User")
                {
                    filter = "WHERE (CreatedBy = @badge OR CreatedBy = @fullName)";
                    parameters.Add("badge", badge);
                    parameters.Add("fullName", fullName);
                }

                var query = GetUnifiedQuery(filter);
                var model = await db.QueryAsync<BuyOffForm>(query, parameters);

                ViewData["ViewTitle"] = "All Tooling Status Tracking";
                return View("ToolingList", model);
            }
            public async Task<IActionResult> PendingApprovals()
            {
                using var db = new SqlConnection(_connString);
                var role = User.FindFirstValue(ClaimTypes.Role);
                var fullName = User.FindFirst("FullName")?.Value;
                string filter = "WHERE (Status = 'SUBMITTED' OR Status LIKE 'PENDING%') ";

                if (role == "Engineer") filter += "AND EngineerApprover = @name AND EngineerAppDate IS NULL";
                else if (role == "Manager") filter += "AND ManagerApprover = @name AND ManagerAppDate IS NULL";
                else if (role == "QA") filter += "AND QAApprover = @name AND QAAppDate IS NULL";
                else if (role == "EHS") filter += "AND EHSApprover = @name AND EHSAppDate IS NULL";
                else return Forbid();

                var model = await db.QueryAsync<BuyOffForm>(GetUnifiedQuery(filter), new { name = fullName });
                return View("ToolingList", model);
            }
        public async Task<IActionResult> ApprovedDashboard()
            {
                using var db = new SqlConnection(_connString);
                string filter = "WHERE Status = 'APPROVED'";

                var model = await db.QueryAsync<BuyOffForm>(GetUnifiedQuery(filter));
                ViewData["ViewTitle"] = "Approved Tooling Dashboard";
                return View("ToolingList", model);
            }
            public async Task<IActionResult> StatusTracking()
            {
                using var db = new SqlConnection(_connString);
                var badge = User.Identity?.Name;
                var role = User.FindFirstValue(ClaimTypes.Role);

                string filter = "WHERE Status != 'APPROVED'";
                if (role == "User")
                {
                    filter += " AND CreatedBy = @badge";
                }

                var model = await db.QueryAsync<BuyOffForm>(GetUnifiedQuery(filter), new { badge });
                ViewData["ViewTitle"] = "Ongoing Status Tracking";
                return View("ToolingList", model);
            }
            [HttpPost]
            [ValidateAntiForgeryToken]
            public async Task<IActionResult> Delete(int id, string toolingType)
            {
                try
                {
                    using var db = new SqlConnection(_connString);
                    string tableName = (toolingType == "Fixture") ? "FixtureBuyOffForms" : "BuyOffForms";
                    var checkQuery = $"SELECT CreatedBy FROM {tableName} WHERE Id = @id";
                    var creator = await db.QueryFirstOrDefaultAsync<string>(checkQuery, new { id });

                    if (creator != User.Identity.Name && !User.IsInRole("Admin"))
                        return Forbid();
                    await db.ExecuteAsync("DELETE FROM ApprovalLogs WHERE FormId = @id", new { id });
                    await db.ExecuteAsync($"DELETE FROM {tableName} WHERE Id = @id", new { id });

                    TempData["Success"] = "Data deleted successfully.";
                    return RedirectToAction("AllList");
                }
                catch (Exception ex)
                {
                    return BadRequest("Error deleting record: " + ex.Message);
                }
            }
        }
    }
