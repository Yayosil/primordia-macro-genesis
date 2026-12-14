using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Primordia.Core
{
    public sealed class LanguageInfo
    {
        public string Code;
        public string Name;
        public string Author;
        public int KeyCount;
        public bool IsExternal;
    }

    /// <summary>
    /// Motor de localización abierta (moddable) para PRIMORDIA.
    /// Carga diccionarios JSON planos desde StreamingAssets/Localization/, <Exe>/Languages/ y persistentDataPath/Languages/.
    /// Las carpetas externas pueden sobrescribir claves oficiales o añadir nuevos idiomas comunitarios en tiempo real.
    /// </summary>
    public static class LocalizationManager
    {
        private sealed class LanguagePack
        {
            public string Code;
            public string Name;
            public string Author;
            public bool IsExternal;
            public readonly Dictionary<string, string> Strings = new Dictionary<string, string>(StringComparer.Ordinal);
        }

        private const string DefaultLanguageCode = "es";

        private static readonly Dictionary<string, LanguagePack> Packs = new Dictionary<string, LanguagePack>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<LanguageInfo> OrderedLanguages = new List<LanguageInfo>(8);

        private static bool _initialized;
        private static string _currentCode = DefaultLanguageCode;

        public static event Action<string> OnLanguageChanged;

        public static string CurrentLanguageCode => _currentCode;
        public static string CurrentLanguageName => Packs.TryGetValue(_currentCode, out LanguagePack p) ? p.Name : _currentCode;
        public static string CurrentLanguageAuthor => Packs.TryGetValue(_currentCode, out LanguagePack p) ? p.Author : "PRIMORDIA Team";
        public static IReadOnlyList<LanguageInfo> AvailableLanguages => OrderedLanguages;

        public static string ExeLanguagesDirectory
        {
            get
            {
                string parent = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
                return string.IsNullOrEmpty(parent) ? string.Empty : Path.Combine(parent, "Languages");
            }
        }

        public static string PersistentLanguagesDirectory => Path.Combine(Application.persistentDataPath, "Languages");

        public static void Initialize(string preferredLanguageCode = DefaultLanguageCode)
        {
            ReloadLanguagesInternal(notifyListeners: false);
            SetLanguage(string.IsNullOrWhiteSpace(preferredLanguageCode) ? DefaultLanguageCode : preferredLanguageCode, notifyListeners: false);
            _initialized = true;
        }

        public static void EnsureInitialized()
        {
            if (!_initialized)
                Initialize(DefaultLanguageCode);
        }

        public static string ActiveLanguageCode => _currentCode;
        public static string ActiveLanguageName => CurrentLanguageName;

        public static LanguageInfo GetActiveLanguageInfo()
        {
            EnsureInitialized();
            for (int i = 0; i < OrderedLanguages.Count; i++)
            {
                if (string.Equals(OrderedLanguages[i].Code, _currentCode, StringComparison.OrdinalIgnoreCase))
                    return OrderedLanguages[i];
            }
            return OrderedLanguages.Count > 0 ? OrderedLanguages[0] : null;
        }

        public static void ReloadLanguages()
        {
            ReloadLanguagesInternal(notifyListeners: true);
        }

        public static void ReloadLanguages(string preferredLanguageCode)
        {
            ReloadLanguagesInternal(notifyListeners: false);
            SetLanguage(string.IsNullOrWhiteSpace(preferredLanguageCode) ? DefaultLanguageCode : preferredLanguageCode, notifyListeners: true);
        }

        private static void ReloadLanguagesInternal(bool notifyListeners)
        {
            Packs.Clear();
            OrderedLanguages.Clear();

            string officialDir = Path.Combine(Application.streamingAssetsPath, "Localization");
            LoadDirectory(officialDir, isExternal: false);

            string exeDir = ExeLanguagesDirectory;
            if (!string.IsNullOrEmpty(exeDir))
                LoadDirectory(exeDir, isExternal: true);

            LoadDirectory(PersistentLanguagesDirectory, isExternal: true);

            foreach (LanguagePack pack in Packs.Values)
            {
                int keyCount = 0;
                foreach (string k in pack.Strings.Keys)
                {
                    if (!k.StartsWith("_meta_", StringComparison.Ordinal))
                        keyCount++;
                }

                OrderedLanguages.Add(new LanguageInfo
                {
                    Code = pack.Code,
                    Name = pack.Name,
                    Author = pack.Author,
                    KeyCount = keyCount,
                    IsExternal = pack.IsExternal
                });
            }

            OrderedLanguages.Sort((a, b) =>
            {
                int rankA = string.Equals(a.Code, "es", StringComparison.OrdinalIgnoreCase) ? 0 : (string.Equals(a.Code, "en", StringComparison.OrdinalIgnoreCase) ? 1 : 2);
                int rankB = string.Equals(b.Code, "es", StringComparison.OrdinalIgnoreCase) ? 0 : (string.Equals(b.Code, "en", StringComparison.OrdinalIgnoreCase) ? 1 : 2);
                if (rankA != rankB) return rankA.CompareTo(rankB);
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });

            if (!Packs.ContainsKey(_currentCode))
            {
                _currentCode = Packs.ContainsKey(DefaultLanguageCode)
                    ? DefaultLanguageCode
                    : (OrderedLanguages.Count > 0 ? OrderedLanguages[0].Code : DefaultLanguageCode);
            }

            _initialized = true;
            if (notifyListeners)
                OnLanguageChanged?.Invoke(_currentCode);
        }

        public static bool SetLanguage(string code, bool notifyListeners = true)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(code))
                code = DefaultLanguageCode;

            string resolved = DefaultLanguageCode;
            if (Packs.TryGetValue(code.Trim(), out LanguagePack found))
                resolved = found.Code;
            else if (Packs.TryGetValue(DefaultLanguageCode, out LanguagePack esPack))
                resolved = esPack.Code;
            else if (OrderedLanguages.Count > 0)
                resolved = OrderedLanguages[0].Code;

            bool changed = !string.Equals(_currentCode, resolved, StringComparison.OrdinalIgnoreCase);
            _currentCode = resolved;

            if (notifyListeners)
                OnLanguageChanged?.Invoke(_currentCode);

            return changed;
        }

        public static bool HasKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            EnsureInitialized();
            return (Packs.TryGetValue(_currentCode, out LanguagePack cur) && cur.Strings.ContainsKey(key))
                   || (Packs.TryGetValue("en", out LanguagePack en) && en.Strings.ContainsKey(key))
                   || (Packs.TryGetValue("es", out LanguagePack es) && es.Strings.ContainsKey(key));
        }

        public static bool HasKeyInLanguage(string code, string key)
        {
            if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(key)) return false;
            EnsureInitialized();
            return Packs.TryGetValue(code, out LanguagePack p) && p.Strings.ContainsKey(key);
        }

        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key))
                return string.Empty;

            EnsureInitialized();

            if (Packs.TryGetValue(_currentCode, out LanguagePack curPack) && curPack.Strings.TryGetValue(key, out string val))
                return val;

            if (!string.Equals(_currentCode, "en", StringComparison.OrdinalIgnoreCase)
                && Packs.TryGetValue("en", out LanguagePack enPack)
                && enPack.Strings.TryGetValue(key, out string enVal))
                return enVal;

            if (!string.Equals(_currentCode, "es", StringComparison.OrdinalIgnoreCase)
                && Packs.TryGetValue("es", out LanguagePack esPack)
                && esPack.Strings.TryGetValue(key, out string esVal))
                return esVal;

            return key;
        }

        public static string GetOrFallback(string key, string fallback)
        {
            if (string.IsNullOrEmpty(key))
                return fallback ?? string.Empty;

            EnsureInitialized();

            if (Packs.TryGetValue(_currentCode, out LanguagePack curPack) && curPack.Strings.TryGetValue(key, out string val))
                return val;
            if (Packs.TryGetValue("en", out LanguagePack enPack) && enPack.Strings.TryGetValue(key, out string enVal))
                return enVal;
            if (Packs.TryGetValue("es", out LanguagePack esPack) && esPack.Strings.TryGetValue(key, out string esVal))
                return esVal;

            return fallback ?? key;
        }

        public static string Format(string key, params object[] args)
        {
            string template = Get(key);
            if (args == null || args.Length == 0)
                return template;

            try
            {
                return string.Format(CultureInfo.InvariantCulture, template, args);
            }
            catch
            {
                return template;
            }
        }

        private static void LoadDirectory(string dir, bool isExternal)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                return;

            string[] files = Directory.GetFiles(dir, "*.json", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < files.Length; i++)
            {
                string filePath = files[i];
                try
                {
                    string json = File.ReadAllText(filePath, Encoding.UTF8);
                    if (!ParseFlatJsonObject(json, out Dictionary<string, string> parsed, out string parseError))
                    {
                        Debug.LogWarning($"[LocalizationManager] JSON inválido omitido ({filePath}): {parseError}");
                        continue;
                    }

                    string fileStem = Path.GetFileNameWithoutExtension(filePath);
                    string code = parsed.TryGetValue("_meta_code", out string mc) && !string.IsNullOrWhiteSpace(mc) ? mc.Trim() : fileStem;
                    string displayName = parsed.TryGetValue("_meta_name", out string mn) && !string.IsNullOrWhiteSpace(mn) ? mn.Trim() : code;
                    string author = parsed.TryGetValue("_meta_author", out string ma) && !string.IsNullOrWhiteSpace(ma) ? ma.Trim() : (isExternal ? "Community" : "PRIMORDIA Team");

                    if (!Packs.TryGetValue(code, out LanguagePack pack))
                    {
                        pack = new LanguagePack
                        {
                            Code = code,
                            Name = displayName,
                            Author = author,
                            IsExternal = isExternal
                        };
                        Packs[code] = pack;
                    }
                    else
                    {
                        if (!string.IsNullOrWhiteSpace(displayName)) pack.Name = displayName;
                        if (!string.IsNullOrWhiteSpace(author)) pack.Author = author;
                        if (isExternal) pack.IsExternal = true;
                    }

                    foreach (KeyValuePair<string, string> kv in parsed)
                    {
                        if (string.IsNullOrEmpty(kv.Key)) continue;
                        pack.Strings[kv.Key] = kv.Value ?? string.Empty;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[LocalizationManager] No se pudo cargar archivo de idioma ({filePath}): {ex.Message}");
                }
            }
        }

        public static bool ParseFlatJsonObject(string json, out Dictionary<string, string> result, out string error)
        {
            result = new Dictionary<string, string>(StringComparer.Ordinal);
            error = null;

            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Archivo vacío.";
                return false;
            }

            int idx = 0;
            if (json[0] == '\uFEFF')
                idx = 1;

            SkipWhitespace(json, ref idx);
            if (idx >= json.Length || json[idx] != '{')
            {
                error = "Se esperaba '{' al inicio del objeto JSON.";
                return false;
            }
            idx++;

            while (idx < json.Length)
            {
                SkipWhitespace(json, ref idx);
                if (idx >= json.Length)
                {
                    error = "Fin inesperado dentro del objeto JSON.";
                    return false;
                }

                if (json[idx] == '}')
                {
                    idx++;
                    return true;
                }

                if (json[idx] == ',')
                {
                    idx++;
                    continue;
                }

                if (json[idx] != '"')
                {
                    error = $"Se esperaba clave entre comillas en posición {idx}.";
                    return false;
                }

                if (!ReadJsonString(json, ref idx, out string key, out error))
                    return false;

                SkipWhitespace(json, ref idx);
                if (idx >= json.Length || json[idx] != ':')
                {
                    error = $"Se esperaba ':' tras la clave '{key}' en posición {idx}.";
                    return false;
                }
                idx++;

                SkipWhitespace(json, ref idx);
                if (idx >= json.Length)
                {
                    error = $"Valor faltante para '{key}'.";
                    return false;
                }

                string val;
                if (json[idx] == '"')
                {
                    if (!ReadJsonString(json, ref idx, out val, out error))
                        return false;
                }
                else
                {
                    if (!ReadPrimitiveAsString(json, ref idx, out val, out error))
                        return false;
                }

                result[key] = val;
            }

            error = "Falta '}' de cierre en el objeto JSON.";
            return false;
        }

        private static void SkipWhitespace(string s, ref int idx)
        {
            while (idx < s.Length)
            {
                char c = s[idx];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                    idx++;
                else
                    break;
            }
        }

        private static bool ReadJsonString(string s, ref int idx, out string value, out string error)
        {
            value = string.Empty;
            error = null;

            if (idx >= s.Length || s[idx] != '"')
            {
                error = $"Comilla inicial esperada en posición {idx}.";
                return false;
            }
            idx++;

            var sb = new StringBuilder(64);
            while (idx < s.Length)
            {
                char c = s[idx++];
                if (c == '"')
                {
                    value = sb.ToString();
                    return true;
                }

                if (c == '\\')
                {
                    if (idx >= s.Length)
                    {
                        error = "Secuencia de escape incompleta.";
                        return false;
                    }

                    char esc = s[idx++];
                    switch (esc)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (idx + 4 > s.Length || !int.TryParse(s.Substring(idx, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int codeUnit))
                            {
                                error = $"Escape unicode inválido cerca de posición {idx}.";
                                return false;
                            }
                            sb.Append((char)codeUnit);
                            idx += 4;
                            break;
                        default:
                            sb.Append(esc);
                            break;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }

            error = "Cadena sin comilla de cierre.";
            return false;
        }

        private static bool ReadPrimitiveAsString(string s, ref int idx, out string value, out string error)
        {
            error = null;
            int start = idx;
            while (idx < s.Length)
            {
                char c = s[idx];
                if (c == ',' || c == '}' || c == ' ' || c == '\t' || c == '\r' || c == '\n')
                    break;
                idx++;
            }

            if (idx == start)
            {
                value = string.Empty;
                error = $"Valor inválido en posición {idx}.";
                return false;
            }

            value = s.Substring(start, idx - start);
            return true;
        }
    }
}
