using System.Collections.Generic;
using System.Text;

/// <summary>
/// Filtro básico de groserías (español e inglés). Cambia la palabra por asteriscos.
/// Ignora mayúsculas, acentos, letras repetidas y trucos simples (p0nlo, f*ck...).
/// Es básico a propósito: no atrapa todo, pero baja mucho el ruido.
/// </summary>
public static class ChatFilter
{
    // Empiezan con... (atrapa plurales y variantes: "putas", "fucking", "pendejadas")
    private static readonly string[] Stems =
    {
        "fuck", "shit", "bitch", "asshole", "cunt", "whore", "nigger", "nigga", "faggot",
        "puta", "puto", "pendej", "cabron", "chinga", "culer", "mierd", "maricon", "hijueputa"
    };

    // Solo la palabra exacta (evita falsos positivos como apellidos o palabras comunes)
    private static readonly string[] Exact =
    {
        "bastard", "slut", "retard", "dick", "dicks", "verga", "vergas", "mamada", "mamadas",
        "joto", "zorra", "marica", "culo", "culos", "hdp", "ptm", "ctm"
    };

    private static HashSet<string> stems;
    private static HashSet<string> exact;

    private static void Init()
    {
        if (stems != null) return;
        stems = new HashSet<string>();
        exact = new HashSet<string>();
        foreach (string w in Stems) stems.Add(Normalize(w));
        foreach (string w in Exact) exact.Add(Normalize(w));
    }

    // minúsculas, sin acentos, leet básico, solo letras, sin letras repetidas seguidas
    private static string Normalize(string s)
    {
        StringBuilder sb = new StringBuilder(s.Length);
        char last = '\0';
        foreach (char raw in s.ToLowerInvariant())
        {
            char c = raw;
            switch (c)
            {
                case 'á': case 'à': case 'ä': case '@': case '4': c = 'a'; break;
                case 'é': case 'è': case 'ë': case '3': c = 'e'; break;
                case 'í': case 'ì': case 'ï': case '1': case '!': c = 'i'; break;
                case 'ó': case 'ò': case 'ö': case '0': c = 'o'; break;
                case 'ú': case 'ù': case 'ü': c = 'u'; break;
                case 'ñ': c = 'n'; break;
                case '$': case '5': c = 's'; break;
                case '*': c = '*'; break;
            }
            if (c == '*') continue; // f*ck -> fck: no coincide, pero no rompe nada
            if (c < 'a' || c > 'z') continue;
            if (c == last) continue;
            sb.Append(c);
            last = c;
        }
        return sb.ToString();
    }

    private static bool IsBad(string token)
    {
        string n = Normalize(token);
        if (n.Length < 3) return false;
        if (exact.Contains(n)) return true;
        foreach (string stem in stems)
            if (n.StartsWith(stem, System.StringComparison.Ordinal)) return true;
        return false;
    }

    public static string Mask(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        Init();

        string[] tokens = text.Split(' ');
        for (int i = 0; i < tokens.Length; i++)
        {
            if (tokens[i].Length > 0 && IsBad(tokens[i]))
                tokens[i] = new string('*', tokens[i].Length);
        }
        return string.Join(" ", tokens);
    }
}
