using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Il2CppPikPok.Localisation;
using UnityEngine;

namespace ITDShared
{
    /// <summary>
    /// Everything the mods show is written in English in the code; T gives the text for it in the language the game is set to. The texts come from the file Translation.txt in the mod's own folder,
    /// one "English : translation" a line, and from every other file there whose name begins with Translation. The Thai file is also inside the mod. What no file has stays English.
    /// </summary>
    static class Tongue
    {
        sealed class Book
        {
            internal string Name, Language = ""; internal bool Always = true; // which language of the game it is for; Always: for any
            internal readonly Dictionary<string, string> Whole = new(); internal readonly List<(Regex Like, string To)> Forms = new(); internal readonly Dictionary<string, string[]> Spoken = new();
        }

        /// Counts up with every change of the language or of the files.
        internal static int Turn { get; private set; }
        static Book inside; static readonly List<Book> files = new(); static List<Book> reading = new(); static readonly Dictionary<string, string> made = new();
        static float asked = -99f; static string now = "", folder, stamp = "";
        static readonly HashSet<string> knownForms = new();

        /// Called once: where the mod keeps its files. The Thai file is packed into the mod.
        internal static void Start(string modFolder)
        {
            folder = modFolder;
            try { using var s = typeof(Tongue).Assembly.GetManifestResourceStream("Translation.txt"); using var r = new StreamReader(s, Encoding.UTF8); inside = Read("the texts inside the mod", r.ReadToEnd(), null); }
            catch (Exception e) { Tools.Complain("Translation: " + e); }
            Look();
        }

        /// The language the game is set to: english, thai, french...
        internal static string Now
        {
            get
            {
                float t = Time.realtimeSinceStartup; if (t - asked < 1f && t >= asked) return now; asked = t;
                try { var l = LocalisationManager.Instance; if (l != null && (l.CurrentLanguage ?? "") is var x && x != now) { now = x; Choose(); } } catch { }
                return now;
            }
        }

        /// Reads the files again when one of them is new or was changed. The settings popup calls it when it opens, so somebody who translates sees the result without a restart.
        internal static void Look()
        {
            try
            {
                var all = folder != null && Directory.Exists(folder) ? Directory.GetFiles(folder, "Translation*.txt").OrderBy(x => Path.GetFileName(x) == "Translation.txt" ? 0 : 1).ThenBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray() : Array.Empty<string>();
                string s = string.Join("|", all.Select(x => x + File.GetLastWriteTimeUtc(x).Ticks + ":" + new FileInfo(x).Length)); if (s == stamp) return; stamp = s; files.Clear();
                foreach (var x in all)
                    try { files.Add(Read(Path.GetFileName(x), File.ReadAllText(x), new List<string>())); } catch (Exception e) { Tools.Complain($"Translation: {Path.GetFileName(x)} can't be read: {e.Message}"); }
            }
            catch (Exception e) { Tools.Complain("Translation: " + e.Message); }
            Choose();
        }

        /// Files for this language first, then those for any language, then what is inside the mod.
        static void Choose()
        {
            Turn++; made.Clear(); reading = files.Where(b => !b.Always && For(b.Language, now)).Concat(files.Where(b => b.Always)).ToList(); if (inside != null && For(inside.Language, now)) reading.Add(inside);
        }

        static string Plain(string x) => Regex.Replace(x.Trim().ToLowerInvariant(), "[^a-z]+", "_").Trim('_');
        /// "Portuguese" and "Chinese" mean every kind of it.
        static bool For(string language, string game) => language.Length > 0 && (game == language || game.StartsWith(language + "_", StringComparison.Ordinal));
        static readonly string[] OfTheGame = { "chinese_simplified", "chinese_traditional", "english", "french", "german", "italian", "japanese", "korean", "portuguese_brazillian", "russian", "spanish", "thai" };

        /// One file. What is wrong in a line is told in the log with its number, and only that line is left out.
        static Book Read(string name, string text, List<string> wrong)
        {
            var b = new Book { Name = name }; int n = 0, at = 0;
            foreach (var raw in text.Split('\n'))
            {
                at++; var l = raw.Trim('\r', ' ', '\t', '\uFEFF'); if (l.Length == 0 || l[0] == '#') continue; if (l.IndexOf('\uFFFD') >= 0) { wrong?.Add($"line {at}: letters that can't be read, save the file as UTF-8"); continue; }
                int i = l.IndexOf(" : ", StringComparison.Ordinal), skip = 3; if (i <= 0 && (i = Colon(l)) > 0) skip = 1;
                if (i <= 0) { if (!Regex.IsMatch(l, "[:\uFF1A]$")) wrong?.Add($"line {at}: no \" : \" between the English text and the translation"); continue; } // nothing behind the colon: not translated yet
                string en = l.Substring(0, i).Trim().Replace("\\n", "\n"), to = l.Substring(i + skip).Trim().Replace("\\n", "\n"); if (to.Length == 0) continue;
                if (en == "Language")
                {
                    string x = Plain(to); if (x is "portuguese_brazilian" or "brazilian_portuguese") x = "portuguese"; b.Language = x; b.Always = x.Length == 0 || x == "any" || !OfTheGame.Any(g => For(x, g));
                    if (b.Always && x != "any") wrong?.Add($"line {at}: the game has no language \"{to}\", so this file is used whatever the game is set to. The game has: English, French, German, Italian, Spanish, Portuguese, Russian, Japanese, Korean, Chinese simplified, Chinese traditional, Thai"); continue;
                }
                if (en[0] == '[')
                {
                    var key = Speaker(en); if (key == null || inside != null && !inside.Spoken.ContainsKey(key.Split(',')[0] + ",tough man")) { wrong?.Add($"line {at}: {en} is not something they talk about"); continue; }
                    if (inside != null && key.Split(',')[1] is not ("" or "man" or "woman") && !inside.Spoken.ContainsKey(key)) { wrong?.Add($"line {at}: nobody talks like \"{key.Split(',')[1]}\""); continue; }
                    var lines = to.Split('|').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray(); if (lines.Length > 0) { b.Spoken[key] = lines; n++; } continue;
                }
                var has = Regex.Matches(en, @"\{\d}").Select(m => m.Value).ToHashSet(); var uses = Regex.Matches(to, @"\{\d}").Select(m => m.Value).ToHashSet();
                if (!uses.IsSubsetOf(has)) { wrong?.Add($"line {at}: {string.Join(" ", uses.Except(has))} is not in the English text"); continue; }
                if (!has.IsSubsetOf(uses)) wrong?.Add($"line {at}: {string.Join(" ", has.Except(uses))} is missing, so a name or a number will not be shown");
                if (inside != null && !inside.Whole.ContainsKey(en) && !knownForms.Contains(en)) wrong?.Add($"line {at}: the mod has no text \"{Short(en)}\", check the English side");
                if (has.Count > 0) { b.Forms.Add((new Regex("^" + Regex.Replace(Regex.Escape(en), @"\\\{(\d)}", "(?<p$1>.+?)") + "$", RegexOptions.Singleline | RegexOptions.CultureInvariant), to)); if (inside == null) knownForms.Add(en); } else b.Whole[en] = to; n++;
            }
            if (wrong != null) { Tools.Log($"{name}: {n} texts, {(b.Always ? "for any language" : "for " + b.Language)}." + (wrong.Count > 0 ? $" {wrong.Count} lines to look at:" : "")); foreach (var w in wrong.Take(30)) Tools.Log("   " + w); if (wrong.Count > 30) Tools.Log($"   and {wrong.Count - 30} more"); }
            return b;
        }
        static string Short(string x) => x.Length > 60 ? x.Substring(0, 57) + "..." : x;

        /// The colon of a line that was written without the spaces around it, or with the wide colon of an Asian keyboard: behind the longest English text of the mod that the line begins with.
        static int Colon(string l)
        {
            int best = -1; if (inside == null) return best;
            foreach (var en in inside.Whole.Keys.Concat(knownForms).Append("Language")) { var x = en.Replace("\n", "\\n"); if (x.Length <= best || !l.StartsWith(x, StringComparison.Ordinal)) continue; int i = x.Length; while (i < l.Length && l[i] == ' ') i++; if (i < l.Length && l[i] is ':' or '\uFF1A') best = i; }
            if (best < 0 && l[0] == '[' && l.IndexOf(']') is var e && e > 0) { int i = e + 1; while (i < l.Length && l[i] == ' ') i++; if (i < l.Length && l[i] is ':' or '\uFF1A') best = i; }
            return best;
        }

        /// "[Waiting, tough man]" as "waiting,tough man", or null.
        static string Speaker(string x) { var m = Regex.Match(x, @"^\[\s*([^,\]]+?)\s*(?:,\s*([^\]]+?)\s*)?]$"); return m.Success ? (m.Groups[1].Value + "," + m.Groups[2].Value).ToLowerInvariant() : null; }

        /// What somebody can say about this: lines for their own way to talk, else for a man or a woman, else for everybody. Null: the English ones.
        internal static string[] Said(string about, string way, string sex)
        {
            _ = Now; about = about.ToLowerInvariant();
            foreach (var b in reading) foreach (var who in new[] { way, sex, "" }) if (b.Spoken.TryGetValue(about + "," + who, out var l)) return l.Select(Shape).ToArray();
            return null;
        }

        internal static string T(string en)
        {
            if (string.IsNullOrEmpty(en)) return en; _ = Now; if (reading.Count == 0) return en; if (made.TryGetValue(en, out var to)) return to; if (made.Count > 2000) made.Clear(); string loose = null;
            foreach (var b in reading)
            {
                if (b.Whole.TryGetValue(en, out to)) return made[en] = Shape(to);
                foreach (var (like, form) in b.Forms)
                    if (like.Match(en) is { Success: true } m)
                    {
                        bool swallowed = false; string whole = Shape(Regex.Replace(form, @"\{(\d)}", x => { string part = m.Groups["p" + x.Groups[1].Value].Value, word = T(part); swallowed |= word == part && Regex.IsMatch(part, @"[.!?]\s"); return word; }));
                        if (!swallowed) return made[en] = whole; loose ??= whole; // a name with another sentence in front of it: it is not this text, but one of several sentences
                    }
            }
            if ((Sentences(en) ?? loose) is { } all) return made[en] = all;
            return made[en] = en;
        }

        /// A text of several sentences or lines is put together from them, when every one of them is known.
        static string Sentences(string en)
        {
            var parts = Regex.Split(en, @"(\n+|(?<=[.!?]) (?=\S))"); if (parts.Length < 3) return null; var o = new StringBuilder();
            for (int i = 0; i < parts.Length; i++) { if (i % 2 == 1 || parts[i].Length == 0) { o.Append(parts[i]); continue; } var t = T(parts[i]); if (t == parts[i]) return null; o.Append(t); }
            return o.ToString();
        }

        // Thai marks stand one above the other. The letters of the game have a second set of them that sit lower or further left, and the game's own texts are written with those. The same is done here.
        const string Tones = "\u0E48\u0E49\u0E4A\u0E4B\u0E4C", Above = "\u0E34\u0E35\u0E36\u0E37\u0E31\u0E4D\u0E47", AboveLeft = "\uF701\uF702\uF703\uF704\uF710\uF711\uF712", Below = "\u0E38\u0E39\u0E3A", Tall = "\u0E1B\u0E1D\u0E1F\u0E2C", Deep = "\u0E0E\u0E0F";
        internal static string Shape(string s)
        {
            var o = s.ToCharArray(); static bool In(string set, char c) => c != '\0' && set.IndexOf(c) >= 0;
            for (int i = 1; i < s.Length; i++)
            {
                char c = s[i], p = s[i - 1], pp = i > 1 ? s[i - 2] : '\0'; int k = Tones.IndexOf(c);
                if (k >= 0)
                {
                    char on = In(Below, p) ? pp : p; bool am = i + 1 < s.Length && s[i + 1] == '\u0E33';
                    if (on >= '\u0E01' && on <= '\u0E2E') { if (In(Tall, on)) o[i] = (char)((am ? 0xF713 : 0xF705) + k); else if (!am) o[i] = (char)(0xF70A + k); }
                    else if (In(Above, p) && In(Tall, pp)) o[i] = (char)(0xF713 + k);
                }
                else if (In(Above, c) && In(Tall, p)) o[i] = AboveLeft[Above.IndexOf(c)];
                else if (In(Below, c) && In(Deep, p)) o[i] = (char)(0xF718 + Below.IndexOf(c));
            }
            return new string(o);
        }
    }
}
