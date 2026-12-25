using BuyOff.Models;
using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Mail;

namespace BuyOff.Services
{
    public interface IEmailService
    {
        Task SendEmailAsync(IEnumerable<string> to, string subject, string body, List<Attachment>? attachments = null);
    }

    public class EmailService : IEmailService
    {
        private readonly SmtpSettings _settings;
        private readonly ILogger<EmailService> _logger;

        public EmailService(IOptions<SmtpSettings> settings, ILogger<EmailService> logger)
        {
            _settings = settings.Value;
            _logger = logger;
        }

        public async Task SendEmailAsync(IEnumerable<string> to, string subject, string body, List<Attachment>? attachments = null)
        {
            try
            {
                var message = new MailMessage
                {
                    From = new MailAddress(_settings.FromAddress, _settings.FromName),
                    Subject = subject,
                    Body = body,
                    IsBodyHtml = true
                };

                foreach (var email in to) message.To.Add(email);
                if (!string.IsNullOrEmpty(_settings.BccAddress)) message.Bcc.Add(_settings.BccAddress);
                if (attachments != null) attachments.ForEach(a => message.Attachments.Add(a));

                using var client = new SmtpClient(_settings.Server, _settings.Port)
                {
                    EnableSsl = _settings.EnableSsl,
                    Credentials = string.IsNullOrEmpty(_settings.Username) ? null : new NetworkCredential(_settings.Username, _settings.Password)
                };

                await client.SendMailAsync(message);
                _logger.LogInformation("Email sent to {To}", string.Join(",", to));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SMTP Error");
            }
        }
    }
}
