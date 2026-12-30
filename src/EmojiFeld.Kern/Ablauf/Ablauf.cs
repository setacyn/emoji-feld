using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using EmojiFeld.Kern.Bausteine;

namespace EmojiFeld.Kern.Ablaeufe;

/// <summary>Eine Taste samt Zusatztasten, benannt wie in „bausteine.json“; nie als Tastencode.</summary>
public sealed record Ablauftaste(bool Strg, bool Umschalt, bool Alt, string Name)
{
    public override string ToString() =>
        (Strg ? "strg+" : string.Empty) + (Umschalt ? "umschalt+" : string.Empty) + (Alt ? "alt+" : string.Empty) + Name;
}

public abstract record Schritt;

/// <summary>Wörtlicher Text; <paramref name="TaktMs"/> 0: am Stück, sonst je sichtbares Zeichen so weit auseinander.</summary>
public sealed record Textschritt(string Text, int TaktMs) : Schritt;

public sealed record Tastenschritt(Ablauftaste Taste, int Mal) : Schritt;

public sealed record Pausenschritt(int Ms) : Schritt;

/// <summary>Ein Ablauf: Schritte, wie oft sie laufen und welche Taste ihn stoppt.</summary>
/// <param name="Schritte">In ihrer Reihenfolge.</param>
/// <param name="Runden">Wie oft alle Schritte laufen; <see cref="Endlos"/>: bis er gestoppt wird.</param>
/// <param name="Stopp">Ob jede Taste stoppt oder nur Esc.</param>
public sealed record Ablauf(IReadOnlyList<Schritt> Schritte, int Runden, Stoppart Stopp)
{
    public const int Endlos = 0;

    /// <summary>
    /// Abdruck über alles, was beim Laufen wirkt. Daran hängt die Freigabe: eine geänderte Notiz ändert ihn nicht,
    /// ein geändertes Zeichen schon.
    /// </summary>
    public string Abdruck
    {
        get
        {
            var kultur = CultureInfo.InvariantCulture;
            var form = new StringBuilder().Append(kultur, $"1|{Runden}|{(int)Stopp}|");

            foreach (var schritt in Schritte)
            {
                // Texte stehen mit ihrer Länge da: kein Inhalt kann wie der nächste Schritt aussehen.
                _ = schritt switch
                {
                    Textschritt t => form.Append(kultur, $"T{t.TaktMs},{t.Text.Length}:{t.Text}|"),
                    Tastenschritt k => form.Append(kultur, $"K{k.Mal},{k.Taste}|"),
                    Pausenschritt p => form.Append(kultur, $"P{p.Ms}|"),
                    _ => throw new InvalidOperationException("Unbekannter Schritt."),
                };
            }

            return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(form.ToString())));
        }
    }
}
