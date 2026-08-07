using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using DotnetWebApiTutorial.Services.Interfaces;

namespace DotnetWebApiTutorial.Tests.Infrastructure;

/// <summary>
/// A test double for <see cref="IEmailSender"/> that captures every "sent"
/// message in memory instead of talking to a real SMTP server. Registered as
/// a singleton in <see cref="Controllers.CustomWebApplicationFactory"/> so
/// messages captured during one HTTP request (e.g. register) remain visible
/// to assertions made after a later request (e.g. confirm-email) returns.
/// </summary>
public class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<CapturedEmail> _messages = new();

    public IReadOnlyList<CapturedEmail> Messages => _messages.ToList();

    public Task SendAsync(string to, string subject, string htmlBody)
    {
        _messages.Enqueue(new CapturedEmail(to, subject, htmlBody));
        return Task.CompletedTask;
    }

    /// <summary>
    /// The most recently captured message sent to <paramref name="to"/>, or
    /// <c>null</c> if none was captured. Case-insensitive on the address, to
    /// match ASP.NET Core Identity's own email normalization.
    /// </summary>
    public CapturedEmail? LastMessageTo(string to) =>
        _messages
            .Where(m => string.Equals(m.To, to, StringComparison.OrdinalIgnoreCase))
            .LastOrDefault();

    public void Clear() => _messages.Clear();
}

public record CapturedEmail(string To, string Subject, string HtmlBody)
{
    private static readonly Regex TokenPattern = new("[?&]token=(?<token>[^&\"]+)", RegexOptions.Compiled);
    private static readonly Regex EmailPattern = new("[?&]email=(?<email>[^&\"]+)", RegexOptions.Compiled);

    /// <summary>
    /// Extracts the URL-decoded <c>token</c> query parameter from the
    /// confirmation/reset link embedded in <see cref="HtmlBody"/> (built by
    /// <c>AuthService.BuildLink</c> as
    /// <c>{AppUrl:Frontend}/{confirm-email|reset-password}?email=...&amp;token=...</c>).
    /// </summary>
    public string ExtractToken()
    {
        var match = TokenPattern.Match(HtmlBody);

        if (!match.Success)
        {
            throw new InvalidOperationException($"No token query parameter found in captured email body: {HtmlBody}");
        }

        return Uri.UnescapeDataString(match.Groups["token"].Value);
    }

    /// <summary>
    /// Extracts the URL-decoded <c>email</c> query parameter from the link,
    /// as a sanity check that the link was built for the expected address.
    /// </summary>
    public string ExtractEmail()
    {
        var match = EmailPattern.Match(HtmlBody);

        if (!match.Success)
        {
            throw new InvalidOperationException($"No email query parameter found in captured email body: {HtmlBody}");
        }

        return Uri.UnescapeDataString(match.Groups["email"].Value);
    }
}
