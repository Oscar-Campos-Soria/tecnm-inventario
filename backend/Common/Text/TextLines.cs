namespace TecnmInventario.Api.Common.Text;

public static class TextLines
{
    /// <summary>
    /// Deja el texto en una sola línea: caracteres de control (CR, LF, tab, NUL…) y espacios repetidos se
    /// vuelven un espacio, sin espacios al inicio ni al final. Para asuntos de correo y títulos de ticket.
    /// </summary>
    public static string SingleLine(string text)
    {
        var builder = new System.Text.StringBuilder(text.Length);
        foreach (var c in text)
        {
            var ch = char.IsControl(c) || char.IsWhiteSpace(c) ? ' ' : c;
            if (ch == ' ' && (builder.Length == 0 || builder[^1] == ' ')) continue;
            builder.Append(ch);
        }

        return builder.ToString().TrimEnd();
    }
}
