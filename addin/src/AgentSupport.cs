using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace TIAgentAI
{
    /// <summary>Pequeño log del Add-In. No registra claves ni contenido de mensajes.</summary>
    internal static class AddInLog
    {
        private static readonly object Gate = new object();
        private static string _file;

        public static string FilePath
        {
            get
            {
                if (_file == null)
                {
                    string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    _file = Path.Combine(Path.Combine(Path.Combine(local, "TIAgentAI"), "logs"), "addin.log");
                }
                return _file;
            }
        }

        public static void Write(string message)
        {
            try
            {
                lock (Gate)
                {
                    string dir = Path.GetDirectoryName(FilePath);
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    File.AppendAllText(FilePath,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + message + Environment.NewLine,
                        Encoding.UTF8);
                }
            }
            catch
            {
                // Un fallo de log nunca debe tumbar TIA.
            }
        }
    }

    /// <summary>Utilidades para el JSON que devuelve el gateway (JavaScriptSerializer).</summary>
    internal static class JsonUtil
    {
        public static JavaScriptSerializer Serializer()
        {
            JavaScriptSerializer s = new JavaScriptSerializer();
            s.MaxJsonLength = int.MaxValue;
            return s;
        }

        public static string ToJson(object value)
        {
            return Serializer().Serialize(value);
        }

        public static Dictionary<string, object> ParseObject(string json)
        {
            return AsDict(Serializer().DeserializeObject(json));
        }

        public static Dictionary<string, object> AsDict(object o)
        {
            return o as Dictionary<string, object>;
        }

        public static object[] AsArray(object o)
        {
            return o as object[];
        }

        public static string Str(Dictionary<string, object> d, string key, string fallback)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return fallback;
            return Convert.ToString(d[key], CultureInfo.InvariantCulture);
        }

        public static bool Bool(Dictionary<string, object> d, string key, bool fallback)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return fallback;
            try { return Convert.ToBoolean(d[key], CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        public static int Int(Dictionary<string, object> d, string key, int fallback)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return fallback;
            try { return Convert.ToInt32(d[key], CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        public static List<string> StringList(object value)
        {
            List<string> list = new List<string>();
            object[] arr = AsArray(value);
            if (arr != null)
            {
                foreach (object item in arr)
                {
                    if (item != null)
                    {
                        string s = Convert.ToString(item, CultureInfo.InvariantCulture);
                        if (!string.IsNullOrWhiteSpace(s)) list.Add(s.Trim());
                    }
                }
            }
            return list;
        }
    }

    /// <summary>Configuración de arranque que el Add-In comparte con el gateway (puerto, rutas).</summary>
    internal sealed class AddInBootstrap
    {
        public int Port;
        public string GatewayDir;
        public string NodePath;
        public string ConfigFile;

        public string GatewayUrl
        {
            get { return "http://127.0.0.1:" + Port.ToString(CultureInfo.InvariantCulture); }
        }

        public static AddInBootstrap Load()
        {
            AddInBootstrap b = new AddInBootstrap();
            b.Port = TiaBuildInfo.DefaultPort;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            b.GatewayDir = Path.Combine(Path.Combine(local, "TIAgentAI"), "gateway");
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            b.NodePath = Path.Combine(Path.Combine(programFiles, "nodejs"), "node.exe");
            b.ConfigFile = Path.Combine(Path.Combine(roaming, "TIAgentAI"), "config.json");
            try
            {
                if (File.Exists(b.ConfigFile))
                {
                    Dictionary<string, object> root = JsonUtil.ParseObject(File.ReadAllText(b.ConfigFile, Encoding.UTF8));
                    if (root != null)
                    {
                        int configuredPort = JsonUtil.Int(root, "port", b.Port);
                        b.Port = configuredPort;
                        Dictionary<string, object> ports = JsonUtil.AsDict(root.ContainsKey("portsByTiaVersion") ? root["portsByTiaVersion"] : null);
                        if (ports != null && ports.ContainsKey(TiaBuildInfo.MajorVersion))
                        {
                            b.Port = JsonUtil.Int(ports, TiaBuildInfo.MajorVersion, configuredPort);
                        }
                        else if (TiaBuildInfo.MajorVersion != "21")
                        {
                            b.Port = TiaBuildInfo.DefaultPort;
                        }
                        Dictionary<string, object> addin = JsonUtil.AsDict(root.ContainsKey("addin") ? root["addin"] : null);
                        if (addin != null)
                        {
                            string dir = JsonUtil.Str(addin, "gatewayDir", "");
                            string node = JsonUtil.Str(addin, "nodePath", "");
                            if (!string.IsNullOrWhiteSpace(dir)) b.GatewayDir = dir;
                            if (!string.IsNullOrWhiteSpace(node)) b.NodePath = node;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                AddInLog.Write("No se pudo leer la configuración de arranque: " + ex.Message);
            }
            return b;
        }
    }

    internal sealed class ProviderInfo
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public string BaseUrl { get; set; }
        public string DefaultModel { get; set; }
        public string ApiKeyEnv { get; set; }
        public bool HasKey { get; set; }
        public bool RequiresApiKey { get; set; }
        public bool Local { get; set; }
        public List<string> Models { get; set; }

        public ProviderInfo()
        {
            Models = new List<string>();
            RequiresApiKey = true;
        }

        public static ProviderInfo FromDict(Dictionary<string, object> d)
        {
            ProviderInfo p = new ProviderInfo();
            p.Id = JsonUtil.Str(d, "id", "");
            p.Label = JsonUtil.Str(d, "label", p.Id);
            p.BaseUrl = JsonUtil.Str(d, "baseUrl", "");
            p.DefaultModel = JsonUtil.Str(d, "defaultModel", "");
            p.ApiKeyEnv = JsonUtil.Str(d, "apiKeyEnv", "");
            p.HasKey = JsonUtil.Bool(d, "hasKey", false);
            p.RequiresApiKey = JsonUtil.Bool(d, "requiresApiKey", true);
            p.Local = JsonUtil.Bool(d, "local", false);
            p.Models = JsonUtil.StringList(d != null && d.ContainsKey("models") ? d["models"] : null);
            if (string.IsNullOrWhiteSpace(p.DefaultModel) && p.Models.Count > 0) p.DefaultModel = p.Models[0];
            return p;
        }
    }

    internal sealed class GatewayStartOutcome
    {
        public bool Started;
        public string Error;
    }

    /// <summary>Arranca el gateway Node. Se invoca fuera del hilo de UI.</summary>
    internal static class GatewayLauncher
    {
        public static bool TryStart(AddInBootstrap cfg, out string error)
        {
            error = null;
            try
            {
                string server = Path.Combine(cfg.GatewayDir, "server.js");
                if (!File.Exists(server))
                {
                    error = "No se encuentra el gateway en: " + server;
                    return false;
                }
                if (!File.Exists(cfg.NodePath))
                {
                    error = "No se encuentra Node.js en: " + cfg.NodePath +
                            ". Edita addin.nodePath en " + cfg.ConfigFile + ".";
                    return false;
                }
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = cfg.NodePath;
                psi.Arguments = "\"" + server + "\"";
                psi.WorkingDirectory = cfg.GatewayDir;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.EnvironmentVariables["TIAGENT_AI_TIA_VERSION"] = TiaBuildInfo.MajorVersion;
                psi.EnvironmentVariables["TIAGENT_AI_PORT"] = cfg.Port.ToString(CultureInfo.InvariantCulture);
                AddInLog.Write("GatewayLauncher: Process.Start " + cfg.NodePath + " \"" + server + "\" cwd=" + cfg.GatewayDir);
                Process p = Process.Start(psi);
                bool ok = p != null;
                AddInLog.Write("GatewayLauncher: Process.Start returned " + ok + (p != null ? " pid=" + p.Id.ToString(CultureInfo.InvariantCulture) : ""));
                if (!ok)
                {
                    error = "No se pudo iniciar el gateway.";
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                AddInLog.Write("Gateway start exception: " + ex);
                error = ex.Message;
                return false;
            }
        }

        public static GatewayStartOutcome TryStartOutcome(AddInBootstrap cfg)
        {
            string error;
            bool ok = TryStart(cfg, out error);
            GatewayStartOutcome outcome = new GatewayStartOutcome();
            outcome.Started = ok;
            outcome.Error = error;
            return outcome;
        }
    }
}
