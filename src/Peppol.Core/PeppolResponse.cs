using System.Globalization;
using System.Xml.Linq;

namespace Peppol.Core;

public sealed record ResponseEntry(string Reference, string Code, string Description);

public sealed record PeppolResponse(string Type, string Sender, string Recipient, DateTimeOffset? IssuedUtc, IReadOnlyList<ResponseEntry> Entries)
{
    public static PeppolResponse? Read(byte[] bytes, string legacyType = "")
    {
        var xml = Ubl.Parse(bytes);
        var roots = xml.Descendants().Where(x => x.Name.LocalName == "ApplicationResponse").ToArray();
        if (roots.Length == 0) return null;
        if (roots.Length != 1) throw new InvalidDataException("A response envelope must contain exactly one ApplicationResponse.");
        var root = roots[0];
        if (root.Name.NamespaceName != "urn:oasis:names:specification:ubl:schema:xsd:ApplicationResponse-2"
            && !(root.Name.NamespaceName.Length == 0 && legacyType.Length > 0))
            throw new InvalidDataException("The response is not a UBL ApplicationResponse.");
        var customization = root.Element(Ubl.Cbc + "CustomizationID")?.Value ?? "";
        var type = customization switch
        {
            "urn:fdc:peppol.eu:poacc:trns:invoice_response:3" => "INVOICE_RESPONSE_RECEIVED",
            "urn:fdc:peppol.eu:poacc:trns:mlr:3" => "MLR_RECEIVED",
            "" when legacyType.Length > 0 => legacyType,
            _ => throw new InvalidDataException("Unsupported ApplicationResponse customization. Notification retained for review.")
        };
        if (legacyType.Length > 0 && type != legacyType)
            throw new InvalidDataException("The response document type does not match the webhook type.");
        var date = root.Element(Ubl.Cbc + "IssueDate")?.Value;
        var time = root.Element(Ubl.Cbc + "IssueTime")?.Value ?? "00:00:00";
        DateTimeOffset? issued = null;
        if (date != null)
        {
            if (!DateTimeOffset.TryParse(date + "T" + time, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var timestamp))
                throw new InvalidDataException("Invalid response issue date/time.");
            issued = timestamp.ToUniversalTime();
        }
        var entries = root.Elements(Ubl.Cac + "DocumentResponse").Select(x =>
        {
            var response = x.Element(Ubl.Cac + "Response");
            var reference = x.Element(Ubl.Cac + "DocumentReference")?.Element(Ubl.Cbc + "ID")?.Value
                ?? response?.Element(Ubl.Cbc + "ReferenceID")?.Value ?? "";
            return new ResponseEntry(reference, response?.Element(Ubl.Cbc + "ResponseCode")?.Value ?? "",
                string.Join("\n", response?.Descendants().Where(y => y.Name == Ubl.Cbc + "Description" || y.Name == Ubl.Cbc + "StatusReason").Select(y => y.Value) ?? []));
        }).ToArray();
        if (entries.Length == 0 || entries.Any(x => x.Code.Length == 0))
            throw new InvalidDataException("Response code or DocumentResponse is missing.");
        if (type == "INVOICE_RESPONSE_RECEIVED" && entries.Length != 1)
            throw new InvalidDataException("An Invoice Response must refer to exactly one document.");
        return new PeppolResponse(type, Party(root, "SenderParty"), Party(root, "ReceiverParty"), issued, entries);
    }

    private static string Party(XElement root, string name)
    {
        var id = root.Element(Ubl.Cac + name)?.Element(Ubl.Cbc + "EndpointID");
        return id == null ? "" : id.Attribute("schemeID")?.Value + ":" + id.Value;
    }
}
