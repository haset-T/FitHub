using System.Text;

namespace FitHub.Application.Reports;

public sealed class CsvExportBuilder
{
    private readonly StringBuilder _sb = new();

    public void AddTitleRow(string title)
    {
        AddRow([title]);
    }

    public void AddBlankRow()
    {
        _sb.Append("\r\n");
    }

    public void AddSection(string sectionTitle, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
    {
        AddRow([sectionTitle]);
        AddRow(headers);
        foreach (var row in rows)
        {
            AddRow(row);
        }
        AddBlankRow();
    }

    public void AddRow(IReadOnlyList<string> cells)
    {
        for (var i = 0; i < cells.Count; i++)
        {
            if (i > 0)
            {
                _sb.Append(',');
            }

            _sb.Append(EscapeCell(cells[i]));
        }

        _sb.Append("\r\n");
    }

    public byte[] BuildUtf8WithBom()
    {
        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(_sb.ToString());
        var result = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, result, preamble.Length, body.Length);
        return result;
    }

    private static string EscapeCell(string? value)
    {
        var text = value ?? string.Empty;

        if (text.Length > 0 && (text[0] == '=' || text[0] == '+' || text[0] == '-' || text[0] == '@'))
        {
            text = "'" + text;
        }

        if (text.IndexOfAny([',', '"', '\r', '\n']) >= 0)
        {
            return $"\"{text.Replace("\"", "\"\"")}\"";
        }

        return text;
    }
}
