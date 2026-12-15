using FitHub.Application.Email;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace FitHub.Infrastructure.Email;

public class MailKitEmailSender(
    IConfiguration configuration,
    ILogger<MailKitEmailSender> logger) : IEmailSender
{
    private const string SmtpHost = "smtp.gmail.com";
    private const int SmtpPort = 587;
    private const int SmtpTimeoutMs = 10_000;

    public async Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string textBody,
        CancellationToken cancellationToken = default)
    {
        var username = configuration["Email:Username"];
        var password = configuration["Email:Password"];

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Email:Username or Email:Password is missing; skipping email to {Email}.", toEmail);
            return;
        }

        var fromName = configuration["Email:FromName"];
        if (string.IsNullOrWhiteSpace(fromName))
        {
            fromName = "FitHubEthiopia";
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(fromName, username));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = subject;

        var bodyBuilder = new BodyBuilder
        {
            HtmlBody = htmlBody,
            TextBody = textBody
        };
        message.Body = bodyBuilder.ToMessageBody();

        using var client = new SmtpClient
        {
            Timeout = SmtpTimeoutMs
        };

        await client.ConnectAsync(SmtpHost, SmtpPort, SecureSocketOptions.StartTls, cancellationToken);
        await client.AuthenticateAsync(username, password, cancellationToken);
        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}
