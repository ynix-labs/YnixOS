using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace YnixOS.Engine;

public sealed record UnattendOptions(string UiLanguage, string UserLocale, string InputLocale, string TimeZone, string? ComputerName, string Architecture = "x64", bool HideEulaPage = false, bool HideWirelessSetup = false);
public sealed record UnattendValidationResult(bool IsValid, IReadOnlyList<string> Errors, string Scope);

/// <summary>Generates and structurally validates conservative locale/OOBE answer-file settings; never accepts credentials.</summary>
public sealed class UnattendService
{
    private static readonly XNamespace Ns = "urn:schemas-microsoft-com:unattend";
    private static readonly Regex Keyboard = new("^[0-9A-Fa-f]{4}:[0-9A-Fa-f]{8}$", RegexOptions.CultureInvariant);
    private static readonly Regex Computer = new("^[A-Za-z0-9](?:[A-Za-z0-9-]{0,13}[A-Za-z0-9])?$", RegexOptions.CultureInvariant);

    public string Generate(UnattendOptions options)
    {
        var errors = ValidateOptions(options);
        if (errors.Count > 0) throw new ArgumentException(string.Join(" ", errors), nameof(options));
        var architecture = options.Architecture.Equals("arm64", StringComparison.OrdinalIgnoreCase) ? "arm64" : "amd64";
        var component = new XElement(Ns + "component", new XAttribute("name", "Microsoft-Windows-Shell-Setup"), new XAttribute("processorArchitecture", architecture), new XAttribute("publicKeyToken", "31bf3856ad364e35"), new XAttribute("language", "neutral"), new XAttribute("versionScope", "nonSxS"),
            options.ComputerName is null ? null : new XElement(Ns + "ComputerName", options.ComputerName), new XElement(Ns + "TimeZone", options.TimeZone));
        var locale = new XElement(Ns + "component", new XAttribute("name", "Microsoft-Windows-International-Core"), new XAttribute("processorArchitecture", architecture), new XAttribute("publicKeyToken", "31bf3856ad364e35"), new XAttribute("language", "neutral"), new XAttribute("versionScope", "nonSxS"), new XElement(Ns + "InputLocale", options.InputLocale), new XElement(Ns + "SystemLocale", options.UiLanguage), new XElement(Ns + "UILanguage", options.UiLanguage), new XElement(Ns + "UserLocale", options.UserLocale));
        var doc = new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement(Ns + "unattend",
            new XElement(Ns + "settings", new XAttribute("pass", "specialize"), component),
            new XElement(Ns + "settings", new XAttribute("pass", "oobeSystem"), locale,
                new XElement(Ns + "component", new XAttribute("name", "Microsoft-Windows-Shell-Setup"), new XAttribute("processorArchitecture", architecture), new XAttribute("publicKeyToken", "31bf3856ad364e35"), new XAttribute("language", "neutral"), new XAttribute("versionScope", "nonSxS"),
                    new XElement(Ns + "OOBE", new XElement(Ns + "HideEULAPage", options.HideEulaPage), new XElement(Ns + "HideWirelessSetupInOOBE", options.HideWirelessSetup), new XElement(Ns + "ProtectYourPC", "3"))))));
        return doc.ToString(SaveOptions.None);
    }

    public UnattendValidationResult Validate(string xml)
    {
        var errors = new List<string>();
        try
        {
            using var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 1024 * 1024 });
            var doc = XDocument.Load(reader);
            if (doc.Root?.Name != Ns + "unattend") errors.Add("O elemento raiz deve ser unattend no namespace de instalação autônoma do Windows.");
            if (doc.Descendants().Any(e => e.Name.LocalName.Equals("Password", StringComparison.OrdinalIgnoreCase) || e.Name.LocalName.Equals("AutoLogon", StringComparison.OrdinalIgnoreCase))) errors.Add("Os elementos Password e AutoLogon não são aceitos por este validador.");
            if (doc.Descendants().Any(e => (e.Name.LocalName is "UILanguage" or "SystemLocale" or "UserLocale" or "InputLocale") && string.IsNullOrWhiteSpace(e.Value))) errors.Add("Os valores de idioma e região não podem ficar vazios.");
        }
        catch (Exception ex) when (ex is XmlException or InvalidOperationException) { errors.Add("O XML está malformado ou não é seguro: " + ex.Message); }
        return new(errors.Count == 0, errors, "Verifica somente sintaxe XML, namespace de instalação autônoma e segurança de credenciais; a compatibilidade com o Windows SIM e a versão de destino não foi verificada.");
    }

    private static List<string> ValidateOptions(UnattendOptions o)
    {
        var errors = new List<string>();
        foreach (var locale in new[] { o.UiLanguage, o.UserLocale })
            try { _ = CultureInfo.GetCultureInfo(locale); } catch (CultureNotFoundException) { errors.Add($"Identificador de idioma não compatível: {locale}."); }
        if (!Keyboard.IsMatch(o.InputLocale)) errors.Add("InputLocale deve usar o formato hexadecimal documentado para layout de teclado (hhhh:hhhhhhhh).");
        try { _ = TimeZoneInfo.FindSystemTimeZoneById(o.TimeZone); } catch (TimeZoneNotFoundException) { errors.Add($"Fuso horário do Windows desconhecido: {o.TimeZone}."); } catch (InvalidTimeZoneException) { errors.Add($"Fuso horário do Windows inválido: {o.TimeZone}."); }
        if (o.ComputerName is not null && (!Computer.IsMatch(o.ComputerName) || o.ComputerName.Length > 15)) errors.Add("O nome do computador deve ter de 1 a 15 caracteres ASCII: letras, números ou hífen interno.");
        if (o.Architecture is not ("x64" or "arm64")) errors.Add("A arquitetura de destino deve ser x64 ou arm64.");
        return errors;
    }
}

