using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace Gestion_d_un_resto.Services;

/// <summary>
/// Réglages SMTP (section « Smtp »). Le mot de passe ne doit PAS être mis dans appsettings.json
/// (le fichier est sur GitHub) : il se met dans les secrets utilisateur (clic droit sur le projet →
/// « Gérer les secrets utilisateur »).
/// </summary>
public class SmtpOptions
{
    public string Hote { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public bool Ssl { get; set; } = true;
    /// <summary>Adresse Gmail utilisée pour envoyer (ex. fourchette.bistro@gmail.com).</summary>
    public string Utilisateur { get; set; } = string.Empty;
    /// <summary>Mot de passe d'application Gmail (16 caractères), pas le mot de passe du compte.</summary>
    public string MotDePasse { get; set; } = string.Empty;
    public string NomExpediteur { get; set; } = "Fourchette Bistro";

    public bool EstConfigure => !string.IsNullOrWhiteSpace(Utilisateur) && !string.IsNullOrWhiteSpace(MotDePasse);
}

public interface IEmailSender
{
    bool EstConfigure { get; }
    Task EnvoyerAsync(string destinataire, string sujet, string html);
}

/// <summary>Envoi réel d'emails par SMTP (Gmail : smtp.gmail.com, port 587, STARTTLS).</summary>
public class SmtpEmailSender : IEmailSender
{
    private readonly SmtpOptions _options;

    public SmtpEmailSender(IOptions<SmtpOptions> options) => _options = options.Value;

    public bool EstConfigure => _options.EstConfigure;

    public async Task EnvoyerAsync(string destinataire, string sujet, string html)
    {
        if (!EstConfigure)
            throw new InvalidOperationException("L'envoi d'emails n'est pas configuré (section Smtp).");

        using var message = new MailMessage
        {
            From = new MailAddress(_options.Utilisateur, _options.NomExpediteur),
            Subject = sujet,
            Body = html,
            IsBodyHtml = true
        };
        message.To.Add(destinataire);

        using var client = new SmtpClient(_options.Hote, _options.Port)
        {
            EnableSsl = _options.Ssl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(_options.Utilisateur, _options.MotDePasse.Replace(" ", ""))
        };
        await client.SendMailAsync(message);
    }
}
