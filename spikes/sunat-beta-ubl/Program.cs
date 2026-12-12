using System.IO.Compression;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Text;
using System.Xml;

Console.WriteLine("=== Spike Fase 3: Validacion UBL 2.1 + Firma XMLDSig + ZIP + Envio Beta ===");

const string nombreBase = "20123456789-01-F001-00000001";
const string xmlMinimo = """
<?xml version="1.0" encoding="UTF-8"?>
<Invoice xmlns="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2"
         xmlns:cac="urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2"
         xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2"
         xmlns:ds="http://www.w3.org/2000/09/xmldsig#"
         xmlns:ext="urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2">
  <ext:UBLExtensions><ext:UBLExtension><ext:ExtensionContent /></ext:UBLExtension></ext:UBLExtensions>
  <cbc:UBLVersionID>2.1</cbc:UBLVersionID>
  <cbc:CustomizationID>2.0</cbc:CustomizationID>
  <cbc:ID>F001-00000001</cbc:ID>
  <cac:Signature>
    <cbc:ID>SignatureSP</cbc:ID>
    <cac:SignatoryParty>
      <cac:PartyIdentification><cbc:ID>20123456789</cbc:ID></cac:PartyIdentification>
    </cac:SignatoryParty>
    <cac:DigitalSignatureAttachment>
      <cac:ExternalReference><cbc:URI>#SignatureSP</cbc:URI></cac:ExternalReference>
    </cac:DigitalSignatureAttachment>
  </cac:Signature>
</Invoice>
""";

var pfxPath = Environment.GetEnvironmentVariable("SUNAT_BETA_PFX_PATH");
var pfxPass = Environment.GetEnvironmentVariable("SUNAT_BETA_PFX_PASSWORD");

if (string.IsNullOrWhiteSpace(pfxPath) || !File.Exists(pfxPath))
{
    Console.Error.WriteLine("ERROR: Define SUNAT_BETA_PFX_PATH apuntando a un certificado .pfx valido antes de ejecutar el spike.");
    return 1;
}

var doc = new XmlDocument { PreserveWhitespace = true };
doc.LoadXml(xmlMinimo);

using (var cert = X509CertificateLoader.LoadPkcs12FromFile(pfxPath, pfxPass))
using (var rsaKey = cert.GetRSAPrivateKey())
{
    if (rsaKey is null)
    {
        Console.Error.WriteLine("ERROR: El certificado PFX no contiene una clave privada RSA compatible.");
        return 1;
    }

    var signedXml = new SignedXml(doc) { SigningKey = rsaKey };
    signedXml.Signature.Id = "SignatureSP";

    var reference = new Reference { Uri = string.Empty };
    reference.AddTransform(new XmlDsigEnvelopedSignatureTransform());
    signedXml.AddReference(reference);

    var keyInfo = new KeyInfo();
    keyInfo.AddClause(new KeyInfoX509Data(cert));
    signedXml.KeyInfo = keyInfo;
    signedXml.ComputeSignature();

    var nsmgr = new XmlNamespaceManager(doc.NameTable);
    nsmgr.AddNamespace("ext", "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2");
    var extNode = doc.SelectSingleNode("//ext:ExtensionContent", nsmgr)
        ?? throw new InvalidOperationException("No se encontro el nodo ext:ExtensionContent.");
    extNode.AppendChild(doc.ImportNode(signedXml.GetXml(), true));
    Console.WriteLine("XML firmado correctamente (Id=SignatureSP).");
}

using var ms = new MemoryStream();
using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
{
    using var writer = new StreamWriter(zip.CreateEntry($"{nombreBase}.xml").Open(), new UTF8Encoding(false));
    writer.Write(doc.OuterXml);
}
var zipBytes = ms.ToArray();
Console.WriteLine($"ZIP firmado listo ({zipBytes.Length} bytes).");

if (string.Equals(Environment.GetEnvironmentVariable("SUNAT_BETA_ENVIAR"), "true", StringComparison.OrdinalIgnoreCase))
{
    var usuarioSol = Environment.GetEnvironmentVariable("SUNAT_BETA_USER") ?? "20123456789MODDATOS";
    var claveSol = Environment.GetEnvironmentVariable("SUNAT_BETA_PASS") ?? "MODDATOS";
    var zipBase64 = Convert.ToBase64String(zipBytes);

    var soapEnvelope = $"""
    <soapenv:Envelope xmlns:soapenv="http://schemas.xmlsoap.org/soap/envelope/"
                      xmlns:ser="http://service.sunat.gob.pe"
                      xmlns:wsse="http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-secext-1.0.xsd">
      <soapenv:Header>
        <wsse:Security>
          <wsse:UsernameToken>
            <wsse:Username>{usuarioSol}</wsse:Username>
            <wsse:Password>{claveSol}</wsse:Password>
          </wsse:UsernameToken>
        </wsse:Security>
      </soapenv:Header>
      <soapenv:Body>
        <ser:sendBill>
          <fileName>{nombreBase}.zip</fileName>
          <contentFile>{zipBase64}</contentFile>
        </ser:sendBill>
      </soapenv:Body>
    </soapenv:Envelope>
    """;

    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
    using var content = new StringContent(soapEnvelope, Encoding.UTF8, "text/xml");
    var response = await http.PostAsync("https://e-beta.sunat.gob.pe/ol-ti-itcpfegem-beta/billService", content);
    var body = await response.Content.ReadAsStringAsync();
    Console.WriteLine($"Respuesta SUNAT Beta HTTP {(int)response.StatusCode}:");
    Console.WriteLine(body.Length > 600 ? body[..600] + "..." : body);
}

return 0;
