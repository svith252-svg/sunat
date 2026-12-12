using System.IO.Compression;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Text;
using System.Xml;

Console.WriteLine("=== Spike Fase 3: Validacion UBL 2.1 + Firma XMLDSig + ZIP ===");
const string xmlMinimo = """
<?xml version="1.0" encoding="UTF-8"?>
<Invoice xmlns="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2"
         xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2"
         xmlns:ext="urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2">
  <ext:UBLExtensions><ext:UBLExtension><ext:ExtensionContent /></ext:UBLExtension></ext:UBLExtensions>
  <cbc:UBLVersionID>2.1</cbc:UBLVersionID>
  <cbc:CustomizationID>2.0</cbc:CustomizationID>
  <cbc:ID>F001-00000001</cbc:ID>
</Invoice>
""";
var doc = new XmlDocument { PreserveWhitespace = true };
doc.LoadXml(xmlMinimo);
var pfxPath = Environment.GetEnvironmentVariable("SUNAT_BETA_PFX_PATH");
var pfxPass = Environment.GetEnvironmentVariable("SUNAT_BETA_PFX_PASSWORD");
if (!string.IsNullOrWhiteSpace(pfxPath) && File.Exists(pfxPath))
{
    var cert = X509CertificateLoader.LoadPkcs12FromFile(pfxPath, pfxPass);
    var signedXml = new SignedXml(doc) { SigningKey = cert.GetRSAPrivateKey() };
    var reference = new Reference { Uri = string.Empty };
    reference.AddTransform(new XmlDsigEnvelopedSignatureTransform());
    signedXml.AddReference(reference);
    var keyInfo = new KeyInfo();
    keyInfo.AddClause(new KeyInfoX509Data(cert));
    signedXml.KeyInfo = keyInfo;
    signedXml.ComputeSignature();
    var nsmgr = new XmlNamespaceManager(doc.NameTable);
    nsmgr.AddNamespace("ext", "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2");
    doc.SelectSingleNode("//ext:ExtensionContent", nsmgr)!.AppendChild(doc.ImportNode(signedXml.GetXml(), true));
    Console.WriteLine("XML firmado correctamente.");
}
using var ms = new MemoryStream();
using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
{
    using var writer = new StreamWriter(zip.CreateEntry("20123456789-01-F001-00000001.xml").Open(), new UTF8Encoding(false));
    writer.Write(doc.OuterXml);
}
Console.WriteLine($"ZIP listo ({ms.Length} bytes).");