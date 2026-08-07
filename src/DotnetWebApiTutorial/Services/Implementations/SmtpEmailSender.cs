using DotnetWebApiTutorial.Services.Interfaces;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace DotnetWebApiTutorial.Services.Implementations;

public class SmtpEmailSender(IConfiguration configuration) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string htmlBody)
    {
        var smtpSection = configuration.GetSection("Smtp");
        var host = smtpSection["Host"] ?? throw new InvalidOperationException("Smtp:Host is not configured.");
        var port = int.Parse(smtpSection["Port"] ?? "25");
        var user = smtpSection["User"];
        var password = smtpSection["Password"];
        var from = smtpSection["From"] ?? throw new InvalidOperationException("Smtp:From is not configured.");

        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(from));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        message.Body = new TextPart("html") { Text = htmlBody };

        using var client = new SmtpClient();

        // Dev setup (Mailpit/mailhog via docker-compose) has no auth — skip
        // TLS/authentication entirely when Smtp:User is empty rather than
        // forcing a handshake the catcher doesn't support.
        var isAuthenticated = !string.IsNullOrWhiteSpace(user);
        var socketOptions = isAuthenticated ? SecureSocketOptions.StartTlsWhenAvailable : SecureSocketOptions.None;

        await client.ConnectAsync(host, port, socketOptions);

        if (isAuthenticated)
        {
            await client.AuthenticateAsync(user!, password ?? string.Empty);
        }

        await client.SendAsync(message);
        await client.DisconnectAsync(true);
    }
}
