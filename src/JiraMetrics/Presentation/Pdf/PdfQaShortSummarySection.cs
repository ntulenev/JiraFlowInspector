using JiraMetrics.Models;

using QuestPDF.Fluent;
using QuestPDF.Helpers;

namespace JiraMetrics.Presentation.Pdf;

/// <summary>
/// Prints the short QA summary in the same column order as the HTML report.
/// </summary>
internal sealed class PdfQaShortSummarySection : IPdfReportSection
{
    /// <inheritdoc />
    public void Compose(ColumnDescriptor column, JiraReportData reportData)
    {
        var fields = QaShortSummary.Build(reportData);
        var rowsPerColumn = (fields.Count + COLUMN_COUNT - 1) / COLUMN_COUNT;
        column.Item().ShowEntire().Column(summary =>
        {
            summary.Spacing(4);
            _ = summary.Item().Text(QaShortSummary.TITLE).Bold().FontSize(12);
            summary.Item().Row(row =>
            {
                row.Spacing(8);
                foreach (var group in fields.Chunk(rowsPerColumn))
                {
                    row.RelativeItem().Column(items =>
                    {
                        foreach (var (label, value) in group)
                        {
                            _ = items.Item().PaddingTop(3).Text(label).FontSize(8);
                            _ = items.Item().Border(0.5f)
                                .BorderColor(Colors.Grey.Lighten2)
                                .Padding(3).Text(value).FontSize(9);
                        }
                    });
                }
            });
        });
    }

    private const int COLUMN_COUNT = 4;
}
