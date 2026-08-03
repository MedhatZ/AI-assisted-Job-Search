using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using JobAgent.Application.Documents;
using UglyToad.PdfPig;

namespace JobAgent.Infrastructure.Documents;

public sealed class CvTextExtractor : ICvTextExtractor
{
    public async Task<string> ExtractTextAsync(
        Stream content,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        await using var ms = new MemoryStream();
        await content.CopyToAsync(ms, cancellationToken);
        ms.Position = 0;

        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (ext == ".pdf" || contentType.Contains("pdf", StringComparison.OrdinalIgnoreCase))
        {
            using var doc = PdfDocument.Open(ms);
            var sb = new StringBuilder();
            foreach (var page in doc.GetPages())
            {
                cancellationToken.ThrowIfCancellationRequested();
                sb.AppendLine(page.Text);
            }

            return sb.ToString();
        }

        if (ext is ".docx" || contentType.Contains("wordprocessingml", StringComparison.OrdinalIgnoreCase)
            || contentType.Contains("officedocument", StringComparison.OrdinalIgnoreCase))
        {
            using var word = WordprocessingDocument.Open(ms, false);
            var body = word.MainDocumentPart?.Document?.Body;
            return body?.InnerText ?? string.Empty;
        }

        using var reader = new StreamReader(ms, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        return await reader.ReadToEndAsync(cancellationToken);
    }
}

public sealed class OpenXmlCvDocumentGenerator : ICvDocumentGenerator
{
    public Task<(Stream Stream, string FileName, string ContentType)> GenerateDocxAsync(
        TailoredCvContent content,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document, true))
        {
            var main = doc.AddMainDocumentPart();
            main.Document = new Document(new Body());
            var body = main.Document.Body!;

            body.AppendChild(Para(content.FullName, bold: true, size: "28"));
            body.AppendChild(Para(content.Title, bold: false, size: "22"));
            body.AppendChild(Para(""));
            body.AppendChild(Para("Professional Summary", bold: true));
            body.AppendChild(Para(content.ProfessionalSummary));
            body.AppendChild(Para(""));
            body.AppendChild(Para("Skills", bold: true));
            body.AppendChild(Para(string.Join(", ", content.Skills)));
            body.AppendChild(Para(""));
            body.AppendChild(Para("Experience", bold: true));
            foreach (var exp in content.Experience)
            {
                body.AppendChild(Para($"{exp.Title} — {exp.Company}", bold: true));
                if (!string.IsNullOrWhiteSpace(exp.Dates)) body.AppendChild(Para(exp.Dates));
                foreach (var bullet in exp.Bullets)
                {
                    body.AppendChild(Para($"• {bullet}"));
                }
            }

            if (content.Projects.Count > 0)
            {
                body.AppendChild(Para(""));
                body.AppendChild(Para("Projects", bold: true));
                foreach (var p in content.Projects) body.AppendChild(Para($"• {p}"));
            }

            if (content.Education.Count > 0)
            {
                body.AppendChild(Para(""));
                body.AppendChild(Para("Education", bold: true));
                foreach (var e in content.Education) body.AppendChild(Para(e));
            }

            if (content.Certifications.Count > 0)
            {
                body.AppendChild(Para(""));
                body.AppendChild(Para("Certifications", bold: true));
                foreach (var c in content.Certifications) body.AppendChild(Para($"• {c}"));
            }

            main.Document.Save();
        }

        stream.Position = 0;
        var fileName = $"tailored-cv-{DateTime.UtcNow:yyyyMMddHHmmss}.docx";
        const string contentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
        return Task.FromResult<(Stream, string, string)>((stream, fileName, contentType));
    }

    private static Paragraph Para(string text, bool bold = false, string size = "20")
    {
        var runProps = new RunProperties(new FontSize { Val = size });
        if (bold) runProps.AppendChild(new Bold());
        var run = new Run(runProps, new Text(text ?? string.Empty));
        return new Paragraph(run);
    }
}
