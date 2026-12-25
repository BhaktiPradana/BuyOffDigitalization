using BuyOff.Models;
using BuyOff.Services;
using Dapper;
using Microsoft.Data.SqlClient;
using System.Net.Mail;

namespace BuyOff.Services
{
    public class ApprovalReminderService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<ApprovalReminderService> _logger;

        public ApprovalReminderService(IServiceProvider serviceProvider, ILogger<ApprovalReminderService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogInformation("Background Service: Checking for pending stencil and fixture approvals...");
                try
                {
                    await ProcessStencilReminders();
                    await ProcessFixtureReminders();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred while sending reminders.");
                }

                await Task.Delay(TimeSpan.FromHours(3), stoppingToken);
            }
        }

        #region Stencil Reminders (Existing Robust Logic)
        private async Task ProcessStencilReminders()
        {
            using var scope = _serviceProvider.CreateScope();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
            var connString = config.GetConnectionString("DefaultConnection");
            string baseUrl = config["ApplicationSettings:BaseUrl"] ?? "";

            using var db = new SqlConnection(connString);
            string sql = @"
        SELECT f.Id, f.ModelName, f.Status,
               u1.Email as VerifiedEmail, u1.FullName as VerifiedName,
               u2.Email as ApprovedEmail, u2.FullName as ApprovedName
        FROM BuyOffForms f
        LEFT JOIN Users u1 ON f.VerifiedBy = u1.FullName OR f.VerifiedBy = u1.EmployeeBadgeNumber
        LEFT JOIN Users u2 ON f.ApprovedBy = u2.FullName OR f.ApprovedBy = u2.EmployeeBadgeNumber
        WHERE (f.Status LIKE 'PENDING%' OR f.Status = 'SUBMITTED')
        AND DATEDIFF(HOUR, f.CreatedAt, GETDATE()) >= 3";

            var pendingItems = await db.QueryAsync<dynamic>(sql);

            foreach (var item in pendingItems)
            {
                string currentStatus = ((string)item.Status).ToUpper();

                if ((currentStatus == "SUBMITTED" || currentStatus == "PENDING_ENGINEER") && !string.IsNullOrEmpty(item.VerifiedEmail))
                {
                    await emailService.SendEmailAsync(new[] { (string)item.VerifiedEmail },
                        $"[URGENT REMINDER] Stencil Verification: {item.ModelName}",
                        GetModernReminderTemplate(item.ModelName, item.VerifiedName, item.Id, baseUrl, "BuyOff", "Verification"));
                }

                else if (currentStatus == "PENDING_MANAGER" && !string.IsNullOrEmpty(item.ApprovedEmail))
                {
                    await emailService.SendEmailAsync(new[] { (string)item.ApprovedEmail },
                        $"[URGENT REMINDER] Stencil Approval: {item.ModelName}",
                        GetModernReminderTemplate(item.ModelName, item.ApprovedName, item.Id, baseUrl, "BuyOff", "Approval"));
                }
            }
        }
        #endregion

        #region Fixture Reminders (New Parallel Logic)
        private async Task ProcessFixtureReminders()
        {
            using var scope = _serviceProvider.CreateScope();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
            var connString = config.GetConnectionString("DefaultConnection");
            string baseUrl = config["ApplicationSettings:BaseUrl"] ?? "";

            using var db = new SqlConnection(connString);
            string sql = @"
        SELECT f.Id, f.SerialNumber, f.Status,
               u1.Email as QA_Email, u1.FullName as QA_Name, f.QAAppDate,
               u2.Email as Mgr_Email, u2.FullName as Mgr_Name, f.ManagerAppDate,
               u3.Email as EHS_Email, u3.FullName as EHS_Name, f.EHSAppDate
        FROM FixtureBuyOffForms f
        LEFT JOIN Users u1 ON f.QAApprover = u1.FullName OR f.QAApprover = u1.EmployeeBadgeNumber
        LEFT JOIN Users u2 ON f.ManagerApprover = u2.FullName OR f.ManagerApprover = u2.EmployeeBadgeNumber
        LEFT JOIN Users u3 ON f.EHSApprover = u3.FullName OR f.EHSApprover = u3.EmployeeBadgeNumber
        WHERE f.Status <> 'APPROVED'
        AND f.Status <> 'DRAFT'
        AND DATEDIFF(HOUR, f.CreatedAt, GETDATE()) >= 3";

            var pendingFixtures = await db.QueryAsync<dynamic>(sql);

            foreach (var f in pendingFixtures)
            {
                if (f.QAAppDate == null && !string.IsNullOrEmpty((string)f.QA_Email))
                {
                    await emailService.SendEmailAsync(new[] { (string)f.QA_Email },
                        $"[URGENT REMINDER] Fixture QA Approval: {f.SerialNumber}",
                        GetModernReminderTemplate((string)f.SerialNumber, (string)f.QA_Name, (int)f.Id, baseUrl, "Fixture", "QA Approval"));
                }
                if (f.ManagerAppDate == null && !string.IsNullOrEmpty((string)f.Mgr_Email))
                {
                    await emailService.SendEmailAsync(new[] { (string)f.Mgr_Email },
                        $"[URGENT REMINDER] Fixture Manager Approval: {f.SerialNumber}",
                        GetModernReminderTemplate((string)f.SerialNumber, (string)f.Mgr_Name, (int)f.Id, baseUrl, "Fixture", "Manager Approval"));
                }
                if (f.EHSAppDate == null && !string.IsNullOrEmpty((string)f.EHS_Email))
                {
                    await emailService.SendEmailAsync(new[] { (string)f.EHS_Email },
                        $"[URGENT REMINDER] Fixture EHS Approval: {f.SerialNumber}",
                        GetModernReminderTemplate((string)f.SerialNumber, (string)f.EHS_Name, (int)f.Id, baseUrl, "Fixture", "EHS Approval"));
                }
            }
        }
        #endregion

        #region Modern Email Template
        private string GetModernReminderTemplate(string itemName, string recipientName, int id, string baseUrl, string controller, string actionRole)
        {
            string detailUrl = $"{baseUrl}/{controller}/Details/{id}";

            return $@"
            <div style='font-family: ""Segoe UI"", Tahoma, Geneva, Verdana, sans-serif; padding: 40px 20px; background-color: #fdf2f2;'>
                <div style='max-width: 600px; margin: auto; background: white; border-radius: 12px; box-shadow: 0 10px 25px rgba(0,0,0,0.1); overflow: hidden; border: 1px solid #feb2b2;'>
                    <div style='background: linear-gradient(135deg, #c53030 0%, #9b2c2c 100%); padding: 30px; text-align: center; color: white;'>
                        <h2 style='margin: 0; font-size: 24px; font-weight: 600; letter-spacing: 1px;'>PENDING ACTION REMINDER</h2>
                        <p style='margin: 5px 0 0 0; opacity: 0.9; font-size: 14px;'>Escalation: Required for more than 3 hours</p>
                    </div>
                    <div style='padding: 35px; color: #2d3748; line-height: 1.6;'>
                        <p style='font-size: 16px;'>Dear <strong>{recipientName}</strong>,</p>
                        <p>This is a formal reminder that the <strong>{controller}</strong> report for <b>{itemName}</b> is still awaiting your <b>{actionRole}</b>. To maintain our production timeline, please review this document immediately.</p>

                        <div style='background: #fff5f5; border-radius: 8px; padding: 20px; margin: 25px 0; border-left: 4px solid #f56565;'>
                            <table style='width: 100%; font-size: 14px; border-collapse: collapse;'>
                                <tr><td style='color: #718096; width: 120px; padding: 4px 0;'>Type</td><td style='font-weight: 600; padding: 4px 0;'>: {controller}</td></tr>
                                <tr><td style='color: #718096; padding: 4px 0;'>Identifier</td><td style='font-weight: 600; padding: 4px 0;'>: {itemName}</td></tr>
                                <tr><td style='color: #718096; padding: 4px 0;'>Required Action</td><td style='font-weight: 600; padding: 4px 0; color: #c53030;'>: {actionRole}</td></tr>
                            </table>
                        </div>

                        <div style='text-align: center; margin-top: 35px;'>
                            <a href='{detailUrl}' style='background-color: #c53030; color: white; padding: 14px 35px; text-decoration: none; border-radius: 8px; font-weight: bold; display: inline-block; box-shadow: 0 4px 6px rgba(197, 48, 48, 0.2);'>REVIEW DOCUMENT</a>
                        </div>

                        <p style='margin-top: 35px; font-size: 13px; color: #718096; text-align: center;'>If you have already processed this request, please disregard this automated email.</p>
                        <hr style='border: 0; border-top: 1px solid #edf2f7; margin: 25px 0;'>
                        <p style='margin: 0; font-size: 14px; text-align: center; color: #4a5568;'>Warm Regards,<br><strong>Tooling BuyOff System</strong></p>
                    </div>
                    <div style='background: #f7fafc; padding: 15px; text-align: center; font-size: 11px; color: #a0aec0;'>
                        OSI Electronics Batam • Automated Buy-Off Notification
                    </div>
                </div>
            </div>";
        }
        #endregion
    }
}
