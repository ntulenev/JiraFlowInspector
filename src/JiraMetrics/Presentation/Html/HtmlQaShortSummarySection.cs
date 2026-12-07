using System.Text;

using JiraMetrics.Models;

namespace JiraMetrics.Presentation.Html;

/// <summary>
/// Renders the short QA summary as a grid of labelled values.
/// </summary>
internal sealed class HtmlQaShortSummarySection : IHtmlReportSection
{
    /// <inheritdoc />
    public string Compose(JiraReportData reportData)
    {
        var html = new StringBuilder();
        _ = html.AppendLine("<section class=\"table-section\" id=\"qa-short-summary\">")
            .Append("<div class=\"section-header\"><h2>").Append(QaShortSummary.TITLE)
            .AppendLine("</h2></div>")
            .AppendLine("<dl class=\"qa-short-fields\">");
        foreach (var (label, value) in QaShortSummary.Build(reportData))
        {
            _ = html.Append("<div><dt>").Append(HtmlPresentationHelpers.Encode(label))
                .Append("</dt><dd>").Append(HtmlPresentationHelpers.Encode(value))
                .AppendLine("</dd></div>");
        }

        return html.AppendLine("</dl></section>").ToString();
    }
}
