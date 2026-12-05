using System.IO.Compression;
using System.Text;
using System.Xml;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Exceptions;

namespace DocReviewer.Api.Services;

public sealed record ExtractedDocumentText(string Text, bool WasTruncated);

public sealed class DocumentTextExtractionException(string message)
    : Exception(message);

public interface IDocumentTextExtractionService
{
    Task<ExtractedDocumentText> ExtractAsync(
        string filePath,
        string fileName,
        CancellationToken cancellationToken);
}

public sealed class DocumentTextExtractionService
    : IDocumentTextExtractionService
{
    private const int MaximumTextCharacters = 120_000;
    private const long MaximumDocxXmlCharacters = 10_000_000;
    private const string TruncationNote =
        "\n\n[A dokumentum szövege a feldolgozási korlát miatt rövidítve lett.]";

    public async Task<ExtractedDocumentText> ExtractAsync(
        string filePath,
        string fileName,
        CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();

        return extension switch
        {
            ".pdf" => ExtractPdf(filePath, cancellationToken),
            ".docx" => ExtractDocx(filePath, cancellationToken),
            ".txt" or ".md" => await ExtractPlainTextAsync(
                filePath,
                cancellationToken),
            _ => throw new DocumentTextExtractionException(
                "Csak PDF, DOCX, TXT és Markdown dokumentum dolgozható fel.")
        };
    }

    private static ExtractedDocumentText ExtractPdf(
        string filePath,
        CancellationToken cancellationToken)
    {
        try
        {
            using var document = PdfDocument.Open(filePath);
            var text = new StringBuilder();

            foreach (var page in document.GetPages())
            {
                cancellationToken.ThrowIfCancellationRequested();
                text.AppendLine(ContentOrderTextExtractor.GetText(page));

                if (text.Length > MaximumTextCharacters)
                {
                    return CreateResult(text.ToString(), wasTruncated: true);
                }
            }

            return CreateResult(text.ToString(), wasTruncated: false);
        }
        catch (PdfDocumentFormatException)
        {
            throw new DocumentTextExtractionException(
                "A PDF sérült, jelszóval védett vagy nem olvasható.");
        }
        catch (PdfDocumentEncryptedException)
        {
            throw new DocumentTextExtractionException(
                "A PDF jelszóval védett; a jelszóval nem védett fájlt töltsd fel.");
        }
        catch (IOException)
        {
            throw new DocumentTextExtractionException(
                "A PDF fájl nem olvasható.");
        }
        catch (Exception error) when (
            error is ArgumentException or InvalidOperationException)
        {
            throw new DocumentTextExtractionException(
                "A PDF sérült, jelszóval védett vagy nem olvasható.");
        }
    }

    private static ExtractedDocumentText ExtractDocx(
        string filePath,
        CancellationToken cancellationToken)
    {
        try
        {
            using var fileStream = File.OpenRead(filePath);
            using var archive = new ZipArchive(fileStream, ZipArchiveMode.Read);
            var documentEntry = archive.GetEntry("word/document.xml");

            if (documentEntry is null ||
                documentEntry.Length > MaximumDocxXmlCharacters)
            {
                throw new DocumentTextExtractionException(
                    "A DOCX fájl sérült vagy túl nagy a biztonságos feldolgozáshoz.");
            }

            using var entryStream = documentEntry.Open();
            using var reader = XmlReader.Create(entryStream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = MaximumDocxXmlCharacters
            });

            var text = new StringBuilder();

            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (reader.NodeType == XmlNodeType.Element &&
                    reader.LocalName == "t")
                {
                    text.Append(reader.ReadElementContentAsString());
                }
                else if (reader.NodeType == XmlNodeType.EndElement &&
                         reader.LocalName == "p")
                {
                    text.AppendLine();
                }

                if (text.Length > MaximumTextCharacters)
                {
                    return CreateResult(text.ToString(), wasTruncated: true);
                }
            }

            return CreateResult(text.ToString(), wasTruncated: false);
        }
        catch (DocumentTextExtractionException)
        {
            throw;
        }
        catch (Exception error) when (
            error is InvalidDataException or XmlException or IOException)
        {
            throw new DocumentTextExtractionException(
                "A DOCX fájl sérült vagy nem olvasható.");
        }
    }

    private static async Task<ExtractedDocumentText> ExtractPlainTextAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        try
        {
            using var stream = File.OpenRead(filePath);
            using var reader = new StreamReader(stream, Encoding.UTF8, true);
            var buffer = new char[8_192];
            var text = new StringBuilder();

            while (text.Length <= MaximumTextCharacters)
            {
                var count = await reader.ReadAsync(
                    buffer.AsMemory(
                        0,
                        Math.Min(
                            buffer.Length,
                            MaximumTextCharacters + 1 - text.Length)),
                    cancellationToken);

                if (count == 0)
                {
                    break;
                }

                text.Append(buffer, 0, count);
            }

            return CreateResult(
                text.ToString(),
                wasTruncated: text.Length > MaximumTextCharacters);
        }
        catch (IOException)
        {
            throw new DocumentTextExtractionException(
                "A szöveges dokumentum nem olvasható.");
        }
    }

    private static ExtractedDocumentText CreateResult(
        string text,
        bool wasTruncated)
    {
        text = text.Replace("\0", "", StringComparison.Ordinal).Trim();

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new DocumentTextExtractionException(
                "A dokumentumból nem nyerhető ki olvasható szöveg. A beszkennelt PDF-ekhez OCR szükséges.");
        }

        if (text.Length > MaximumTextCharacters)
        {
            wasTruncated = true;
            text = text[..MaximumTextCharacters].TrimEnd();
        }

        if (wasTruncated)
        {
            text += TruncationNote;
        }

        return new ExtractedDocumentText(text, wasTruncated);
    }
}
