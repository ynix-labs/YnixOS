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
            var root = doc.Root;
            if (root?.Name != Ns + "unattend") errors.Add("O elemento raiz deve ser unattend no namespace de instalação autônoma do Windows.");
            else
            {
                var stages = root.Elements(Ns + "settings").ToArray();
                if (root.Attributes().Any(a => !a.IsNamespaceDeclaration) || root.Elements().Any(e => e.Name != Ns + "settings") || stages.Length != 2) errors.Add("O arquivo deve conter somente as etapas specialize e oobeSystem.");
                if (stages.Select(s => (string?)s.Attribute("pass")).Distinct(StringComparer.Ordinal).Count() != stages.Length) errors.Add("As etapas não podem se repetir.");
                foreach (var stage in stages)
                {
                    var pass = (string?)stage.Attribute("pass") ?? string.Empty;
                    if (stage.Attributes().Count() != 1 || pass is not ("specialize" or "oobeSystem")) errors.Add("A etapa deve declarar somente pass=specialize ou pass=oobeSystem.");
                    var components = stage.Elements(Ns + "component").ToArray();
                    if (stage.Elements().Any(e => e.Name != Ns + "component") || components.Length is < 1 or > 2) errors.Add("A etapa contém componentes não permitidos.");
                    var names = components.Select(c => (string?)c.Attribute("name")).ToArray();
                    if (pass == "specialize" && (names.Length != 1 || names[0] != "Microsoft-Windows-Shell-Setup") ||
                        pass == "oobeSystem" && (names.Length != 2 || names.Distinct(StringComparer.Ordinal).Count() != 2 || !names.Contains("Microsoft-Windows-Shell-Setup") || !names.Contains("Microsoft-Windows-International-Core")))
                        errors.Add("A etapa não contém o conjunto esperado de componentes seguros.");
                    foreach (var component in components) ValidateComponent(component, pass, errors);
                }
            }
        }
        catch (Exception ex) when (ex is XmlException or InvalidOperationException) { errors.Add("O XML está malformado ou não é seguro: " + ex.Message); }
        return new(errors.Count == 0, errors, "Verifica sintaxe, namespace e uma lista restrita de idioma/OOBE; não substitui a validação do Windows SIM nem a compatibilidade com a versão de destino.");
    }

    private static void ValidateComponent(XElement component, string pass, List<string> errors)
    {
        var name = (string?)component.Attribute("name");
        var architecture = (string?)component.Attribute("processorArchitecture");
        if (component.Attributes().Count() != 5 || name is not ("Microsoft-Windows-Shell-Setup" or "Microsoft-Windows-International-Core") ||
            architecture is not ("amd64" or "arm64") || (string?)component.Attribute("publicKeyToken") != "31bf3856ad364e35" ||
            (string?)component.Attribute("language") != "neutral" || (string?)component.Attribute("versionScope") != "nonSxS")
        { errors.Add("O componente contém nome ou atributos fora da lista permitida."); return; }

        var allowed = pass == "specialize" && name == "Microsoft-Windows-Shell-Setup" ? new[] { "ComputerName", "TimeZone" } :
            pass == "oobeSystem" && name == "Microsoft-Windows-International-Core" ? new[] { "InputLocale", "SystemLocale", "UILanguage", "UserLocale" } :
            pass == "oobeSystem" && name == "Microsoft-Windows-Shell-Setup" ? new[] { "OOBE" } : [];
        if (allowed.Length == 0 || component.Elements().Any(e => e.Name.Namespace != Ns || !allowed.Contains(e.Name.LocalName)))
        { errors.Add("O componente não corresponde à etapa permitida."); return; }
        if (component.Elements().Select(e => e.Name.LocalName).Distinct(StringComparer.Ordinal).Count() != component.Elements().Count()) errors.Add("Uma opção não pode aparecer mais de uma vez no mesmo componente.");
        if (name == "Microsoft-Windows-International-Core" && allowed.Any(x => component.Element(Ns + x) is null)) errors.Add("Todos os campos de idioma e teclado são obrigatórios.");
        if (name == "Microsoft-Windows-Shell-Setup" && pass == "specialize" && component.Element(Ns + "TimeZone") is null) errors.Add("O fuso horário é obrigatório na etapa specialize.");

        foreach (var element in component.Elements())
        {
            if (element.Attributes().Any() || (element.Name.LocalName != "OOBE" && element.Elements().Any())) { errors.Add($"A opção {element.Name.LocalName} possui estrutura não permitida."); continue; }
            switch (element.Name.LocalName)
            {
                case "ComputerName": if (!Computer.IsMatch(element.Value) || element.Value.Length > 15) errors.Add("O nome do computador é inválido."); break;
                case "TimeZone": try { _ = TimeZoneInfo.FindSystemTimeZoneById(element.Value); } catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException) { errors.Add("O fuso horário não é conhecido pelo Windows."); } break;
                case "InputLocale": if (!Keyboard.IsMatch(element.Value)) errors.Add("O layout de teclado está fora do formato permitido."); break;
                case "SystemLocale": case "UILanguage": case "UserLocale": try { _ = CultureInfo.GetCultureInfo(element.Value); } catch (CultureNotFoundException) { errors.Add($"O identificador de idioma {element.Value} é inválido."); } break;
                case "OOBE":
                    var options = element.Elements().ToArray();
                    if (options.Length != 3 || options.Select(e => e.Name).Distinct().Count() != options.Length) errors.Add("OOBE deve conter as três opções seguras uma única vez.");
                    foreach (var option in options)
                    {
                        var valid = option.Name.Namespace == Ns && !option.Attributes().Any() && !option.Elements().Any() && (option.Name.LocalName switch
                        { "HideEULAPage" or "HideWirelessSetupInOOBE" => option.Value is "true" or "false", "ProtectYourPC" => option.Value is "1" or "2" or "3", _ => false });
                        if (!valid) errors.Add($"A opção OOBE {option.Name.LocalName} não é permitida ou tem valor inválido.");
                    }
                    break;
            }
        }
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

