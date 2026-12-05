using iText.Kernel.Colors;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas;
using iText.Layout;
using iText.Layout.Element;
using iText.Layout.Properties;

namespace EduHub.Services.Certificates;

public interface ICertificatePdfRenderer
{
    byte[] Render(CertificateDetails certificate);
}

public sealed class CertificatePdfRenderer : ICertificatePdfRenderer
{
    public byte[] Render(CertificateDetails certificate)
    {
        using var output = new MemoryStream();
        using (var pdf = new PdfDocument(new PdfWriter(output)))
        using (var document = new Document(pdf, PageSize.A4.Rotate()))
        {
            pdf.GetDocumentInfo().SetTitle("EduHub Certificate of Completion")
                .SetAuthor("EduHub").SetMoreInfo("PDFLibrary", "iText Community, copyright Apryse, AGPLv3");
            var blue = new DeviceRgb(37, 99, 235);
            var page = pdf.AddNewPage();
            var size = page.GetPageSize();
            new PdfCanvas(page).SetStrokeColor(blue).SetLineWidth(2)
                .Rectangle(22, 22, size.GetWidth()-44, size.GetHeight()-44).Stroke()
                .SetLineWidth(0.5f).Rectangle(31, 31, size.GetWidth()-62, size.GetHeight()-62).Stroke();
            document.SetMargins(70,65,65,65);
            document.SetTextAlignment(TextAlignment.CENTER);
            document.Add(new Paragraph("EduHub").SetFontColor(blue).SetFontSize(22));
            document.Add(new Paragraph("Certificate of Completion").SetFontSize(32).SetMarginTop(28));
            document.Add(new Paragraph("Presented to").SetFontSize(13));
            document.Add(new Paragraph(certificate.Recipient).SetFontColor(blue).SetFontSize(28));
            document.Add(new Paragraph(certificate.CourseTitle).SetFontSize(21));
            document.Add(new Paragraph($"Instructor: {certificate.Instructor}").SetMarginTop(20));
            document.Add(new Paragraph($"Completed {certificate.CompletedAtUtc:dd MMMM yyyy}"));
            document.Add(new Paragraph($"Verification code: {certificate.Code}").SetFontSize(11).SetMarginTop(20));
        }
        return output.ToArray();
    }
}
