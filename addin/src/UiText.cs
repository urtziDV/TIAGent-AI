using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace TIAgentAI
{
    /// <summary>Localización de la interfaz del Add-In (español por defecto, inglés opcional).</summary>
    internal static class UiText
    {
        private static string _language = LoadLanguage();

        public static bool IsEnglish
        {
            get { return _language == "en"; }
        }

        public static string Language
        {
            get { return _language; }
        }

        private static string LanguageFile
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(Path.Combine(appData, "TIAgentAI"), "ui-language.txt");
            }
        }

        private static string LoadLanguage()
        {
            try
            {
                string env = Environment.GetEnvironmentVariable("TIAGENT_AI_UI_LANG");
                if (!string.IsNullOrEmpty(env))
                {
                    env = env.Trim().ToLowerInvariant();
                    if (env == "en" || env == "es") return env;
                }
                string file = LanguageFile;
                if (File.Exists(file))
                {
                    string value = (File.ReadAllText(file) ?? "").Trim().ToLowerInvariant();
                    if (value == "en" || value == "es") return value;
                }
            }
            catch { }
            return "es";
        }

        public static void SetEnglish(bool english)
        {
            _language = english ? "en" : "es";
            try
            {
                if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TIAGENT_AI_UI_LANG")))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(LanguageFile));
                    File.WriteAllText(LanguageFile, _language);
                }
            }
            catch { }
        }

        public static void Toggle()
        {
            SetEnglish(!IsEnglish);
        }

        /// <summary>Traduce un texto de la interfaz. Si no hay traducción, devuelve el original.</summary>
        public static string T(string text)
        {
            if (string.IsNullOrEmpty(text) || !IsEnglish) return text;
            string value;
            if (UiTranslations.English.TryGetValue(text, out value)) return value;
            foreach (KeyValuePair<string, string> pair in UiTranslations.Prefixes)
            {
                if (text.StartsWith(pair.Key, StringComparison.Ordinal))
                    return pair.Value + text.Substring(pair.Key.Length);
            }
            return text;
        }

        private static string TranslateForApply(string text, bool toEnglish)
        {
            if (string.IsNullOrEmpty(text)) return text;
            if (toEnglish)
            {
                string value;
                if (UiTranslations.English.TryGetValue(text, out value)) return value;
                foreach (KeyValuePair<string, string> pair in UiTranslations.Prefixes)
                {
                    if (text.StartsWith(pair.Key, StringComparison.Ordinal))
                        return pair.Value + text.Substring(pair.Key.Length);
                }
                return text;
            }
            return text;
        }

        private static bool IsInputControl(Control c)
        {
            return c is TextBoxBase || c is ComboBox || c is ListBox || c is ListView ||
                   c is DataGridView || c is RichTextBox || c is PropertyGrid;
        }

        private static void ApplyItems(ToolStripItemCollection items, bool toEnglish)
        {
            if (items == null) return;
            foreach (ToolStripItem item in items)
            {
                if (item == null) continue;
                if (toEnglish)
                {
                    string translated = TranslateForApply(item.Text, true);
                    if (translated != item.Text)
                    {
                        if (item.Tag == null) item.Tag = item.Text;
                        item.Text = translated;
                    }
                }
                else if (item.Tag is string)
                {
                    item.Text = (string)item.Tag;
                    item.Tag = null;
                }
                ToolStripDropDownItem drop = item as ToolStripDropDownItem;
                if (drop != null) ApplyItems(drop.DropDownItems, toEnglish);
            }
        }

        private static void ApplyControl(Control c, bool toEnglish)
        {
            if (c == null || IsInputControl(c)) return;
            if (toEnglish)
            {
                string translated = TranslateForApply(c.Text, true);
                if (translated != c.Text)
                {
                    if (c.Tag == null) c.Tag = c.Text;
                    c.Text = translated;
                }
            }
            else if (c.Tag is string)
            {
                c.Text = (string)c.Tag;
                c.Tag = null;
            }
            ToolStrip strip = c as ToolStrip;
            if (strip != null) ApplyItems(strip.Items, toEnglish);
            foreach (Control child in c.Controls) ApplyControl(child, toEnglish);
        }

        public static void Apply(Control root, bool toEnglish)
        {
            if (root == null) return;
            if (toEnglish)
            {
                ApplyControl(root, true);
                return;
            }
            // Al volver a español se restauran los textos originales guardados al traducir.
            ApplyControl(root, false);
        }

        public static void ApplyMenu(ToolStripItemCollection items, bool toEnglish)
        {
            ApplyItems(items, toEnglish);
        }
    }
}
