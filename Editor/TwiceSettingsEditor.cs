using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using Newtonsoft.Json.Linq;
using TwiceSDK;

namespace TwiceSDK.Editor
{
    /// <summary>
    /// Custom inspector for <see cref="TwiceSettings"/>: modular foldout sections plus
    /// Remote Config test tools — fetch the live config JSON to the console, and log
    /// "how to read it" code snippets generated from the game's real keys.
    /// </summary>
    [CustomEditor(typeof(TwiceSettings))]
    public class TwiceSettingsEditor : UnityEditor.Editor
    {
        static bool _project = true, _init = true, _modules = true, _version = true, _identity = true, _analytics = true, _remote = true, _rateus, _env, _debug;
        bool _fetching;
        string _lastResponse;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var s = (TwiceSettings)target;

            EditorGUILayout.Space(2);
            EditorGUILayout.LabelField("Twice SDK", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("analytics + remote config", EditorStyles.miniLabel);
            EditorGUILayout.Space(4);

            Section(ref _project, "Project", () =>
            {
                Prop("apiKey", "API Key (X-App-Key)");
                Prop("endpointBaseUrl", "Endpoint Base URL");
            });

            Section(ref _init, "Initialization", () =>
            {
                Prop("initialization", "Init Mode");
                if (s.initialization == InitializationMode.RequireBootstrap)
                    EditorGUILayout.HelpBox("RequireBootstrap: SDK boot'ta KENDİLİĞİNDEN başlamaz. " +
                        "Yalnızca sahnedeki TwiceSDK prefab'i (TwiceBootstrap) Twice.Initialize() çağırınca başlar. " +
                        "Prefab yoksa hiçbir modül init olmaz (event/ağ/version-check/remote-config çalışmaz).", MessageType.Info);
                else
                    EditorGUILayout.HelpBox("Auto (varsayılan): SDK boot'ta bu asset'ten otomatik başlar. " +
                        "Sıralı init + güncelleme promptu için TwiceSDK prefab'ini de ekleyebilirsin.", MessageType.None);
            });

            Section(ref _modules, "Modules", () =>
            {
                Prop("enableAnalytics", "Analytics");
                Prop("enableRemoteConfig", "Remote Config");
                Prop("enableVersionCheck", "Version Checker");
                Prop("enableLeaderboards", "Leaderboards");
                Prop("enablePushNotifications", "Notifications (Push)");
                Prop("enableRateUs", "Rate Us");
                EditorGUILayout.HelpBox("Kapalı bir modül init olmaz / ağ çağrısı yapmaz. Kullanmadığın modülü kapat.\nPush için ayrıca Firebase Messaging import edilmeli ve TWICE_FCM define eklenmeli.", MessageType.None);
            });

            Section(ref _version, "Version Check", () =>
            {
                using (new EditorGUI.DisabledScope(!s.enableVersionCheck))
                {
                    Prop("versionCheckRetryUntilAnswered", "Retry Until Answered");
                    Prop("promptOptionalUpdate", "Prompt Optional Update");
                    Prop("fallbackAppleAppId", "Fallback Apple App Id");
                }
                if (!s.enableVersionCheck)
                    EditorGUILayout.HelpBox("Version Checker modülü kapalı: kontrol yapılmaz, Twice.VersionGatePassed hemen true olur.", MessageType.None);
                else if (s.versionCheckRetryUntilAnswered)
                    EditorGUILayout.HelpBox("Sıkı kapı: sunucu cevap vermeden Twice.VersionGatePassed true olmaz. İstek başarısızsa tekrar denenir " +
                        "(2/4/8/15 sn, cihaz internete dönünce hemen; oyun da TwiceVersionChecker.RetryNow() çağırabilir). " +
                        "Yükleme ekranı Twice.VersionGatePassed && !Twice.IsUpdateForced beklemeli.", MessageType.Info);
                else
                    EditorGUILayout.HelpBox("Tek deneme: istek başarısızsa 'güncelleme yok' sayılır.", MessageType.None);
                if (s.enableVersionCheck && !s.promptOptionalUpdate)
                    EditorGUILayout.HelpBox("Opsiyonel güncellemede pencere çıkmaz; yalnız zorunlu (minimum altı) güncelleme pencereyi açar.", MessageType.None);
            });

            Section(ref _identity, "Identity", () =>
            {
                Prop("useDeviceIdentifier", "Use Device Identifier");
                if (s.useDeviceIdentifier)
                    EditorGUILayout.HelpBox("Oyuncu kimliği = cihaz kimliği (iOS = IDFV, IDFA değil). " +
                        "Reinstall'da aynı oyuncu; iOS'ta aynı kullanıcı tüm oyunlarında tanınır. " +
                        "Cihaz kimliği KVKK/GDPR'da kişisel veridir — aydınlatma metnine ekle.", MessageType.Info);
                else
                    EditorGUILayout.HelpBox("Rastgele GUID kullanılır (lokal saklanır, uninstall'da sıfırlanır).", MessageType.None);
            });

            Section(ref _analytics, "Analytics", () =>
            {
                Prop("autoTrackSessions");
                Prop("flushIntervalSeconds");
                Prop("maxBatchSize");
            });

            Section(ref _remote, "Remote Config", () =>
            {
                Prop("autoFetchRemoteConfig");
                EditorGUILayout.Space(4);

                using (new EditorGUI.DisabledScope(_fetching || string.IsNullOrEmpty(s.apiKey)))
                {
                    if (GUILayout.Button(_fetching ? "Fetching…" : "Fetch Remote Config → Console"))
                        FetchToConsole(s);
                }
                if (GUILayout.Button("How to use (log code snippets → Console)"))
                    LogHowTo();

                if (string.IsNullOrEmpty(s.apiKey))
                    EditorGUILayout.HelpBox("Set the API Key above to fetch remote config.", MessageType.Info);
            });

            Section(ref _rateus, "Rate Us", () =>
            {
                Prop("rateUsMode", "Mode");
                // Levels list drawn manually — a List's built-in foldout can't be nested inside a
                // FoldoutHeaderGroup (Section), which is what threw the "can't nest foldout Headers" error.
                var levels = serializedObject.FindProperty("rateUsLevels");
                if (levels != null)
                {
                    EditorGUILayout.LabelField("Levels", "Rate Us göstermek istediğin level no'ları");
                    EditorGUI.indentLevel++;
                    int removeAt = -1;
                    for (int i = 0; i < levels.arraySize; i++)
                    {
                        EditorGUILayout.BeginHorizontal();
                        // No "Level N" prefix — the row index is not the value; just show the number field.
                        EditorGUILayout.PropertyField(levels.GetArrayElementAtIndex(i), GUIContent.none);
                        if (GUILayout.Button("Sil", GUILayout.Width(40))) removeAt = i;
                        EditorGUILayout.EndHorizontal();
                    }
                    if (removeAt >= 0) levels.DeleteArrayElementAtIndex(removeAt);
                    if (GUILayout.Button("+ Level ekle")) levels.arraySize++;
                    EditorGUI.indentLevel--;
                }
                if (s.rateUsMode == RateUsMode.AskFirst)
                {
                    EditorGUILayout.HelpBox("Oyun kodundan TwiceRateUs.Show() çağır. 'Evet' → native review; 'Hayır' → kapanır.\n" +
                        "AskFirst penceresi ayrı bir Canvas prefab'idir: Assets/TwiceSDK/Examples/Resources/TwiceRateUsPanel.prefab " +
                        "(metinler dahil görünümü oradan düzenle; Show() çağrılınca runtime'da oluşturulur).", MessageType.None);
                }
                else
                {
                    EditorGUILayout.HelpBox("Direct: TwiceRateUs.Show() doğrudan native review'ı açar (iOS SKStoreReviewController / Android Play In-App Review).", MessageType.None);
                }
                EditorGUILayout.HelpBox("Levels listesi yalnızca veridir; SDK otomatik kullanmaz. Oyun kodundan okuyup uygun level'da Show() çağırırsın.", MessageType.None);
                EditorGUILayout.HelpBox("Android Play In-App Review kütüphanesi pakette gömülü gelir (TwiceReview.androidlib → com.google.android.play:review:2.0.1) ve " +
                    "build sırasında otomatik eklenir; ayrıca bir şey yapmana gerek yok. Kütüphane bir sebeple yoksa Play Store sayfasına düşer.", MessageType.Info);
            });

            Section(ref _env, "Environment", () =>
            {
                Prop("environment");
                Prop("editorPlatformOverride", "Editor Platform Override");
                if (s.editorPlatformOverride != EditorPlatform.None)
                    EditorGUILayout.HelpBox("Editor only: events + version check report '" + s.editorPlatformOverride +
                        "' instead of Editor, so this build's version reaches the Version Checker. Ignored in real builds.", MessageType.Info);
            });
            Section(ref _debug, "Debug", () => Prop("debugLogging"));

            if (serializedObject.ApplyModifiedProperties())
            {
                // Keep the TWICE_FCM scripting define in sync with the Push toggle (+ Firebase presence).
                TwicePushDefineSync.Sync();
                // Auto-enable the iOS push capability (Mobile Notifications) when push is on.
                TwicePushiOSSetup.Sync();
            }
        }

        // ---- UI helpers -----------------------------------------------------

        void Section(ref bool open, string title, System.Action body)
        {
            open = EditorGUILayout.BeginFoldoutHeaderGroup(open, title);
            if (open)
            {
                EditorGUI.indentLevel++;
                body();
                EditorGUI.indentLevel--;
                EditorGUILayout.Space(4);
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        void Prop(string name, string label = null)
        {
            var p = serializedObject.FindProperty(name);
            if (p == null) return;
            if (label == null) EditorGUILayout.PropertyField(p);
            else EditorGUILayout.PropertyField(p, new GUIContent(label));
        }

        // ---- Remote Config test tools --------------------------------------

        void FetchToConsole(TwiceSettings s)
        {
            _fetching = true;
            Repaint();
            string url = s.endpointBaseUrl.TrimEnd('/') + "/sdk/config";
            var req = UnityWebRequest.Get(url);
            req.SetRequestHeader("X-App-Key", s.apiKey);
            req.SendWebRequest();

            EditorApplication.CallbackFunction poll = null;
            poll = () =>
            {
                if (!req.isDone) return;
                EditorApplication.update -= poll;
                _fetching = false;
                if (req.result == UnityWebRequest.Result.Success && req.responseCode >= 200 && req.responseCode < 300)
                {
                    _lastResponse = req.downloadHandler.text;
                    Debug.Log("[Twice Remote Config] GET " + url + "\n" + Pretty(_lastResponse));
                }
                else
                {
                    Debug.LogError($"[Twice Remote Config] fetch failed: {req.responseCode} {req.error}\n{req.downloadHandler.text}");
                }
                req.Dispose();
                Repaint();
            };
            EditorApplication.update += poll;
        }

        static string Pretty(string json)
        {
            try { return JToken.Parse(json).ToString(Newtonsoft.Json.Formatting.Indented); }
            catch { return json; }
        }

        void LogHowTo()
        {
            var sb = new StringBuilder();
            sb.AppendLine("// === Twice Remote Config — how to read values in code ===");
            sb.AppendLine("using TwiceSDK.RemoteConfig;");
            sb.AppendLine();

            JObject cfg = null;
            int version = 0;
            if (!string.IsNullOrEmpty(_lastResponse))
            {
                try { var root = JObject.Parse(_lastResponse); cfg = root["config"] as JObject; version = (int?)root["version"] ?? 0; }
                catch { }
            }

            if (cfg != null && cfg.Count > 0)
            {
                sb.AppendLine($"// Generated from this game's live config (v{version}):");
                foreach (var p in cfg.Properties())
                    sb.AppendLine(Snippet(p.Name, p.Value));
            }
            else
            {
                sb.AppendLine("// No live config yet — example keys (press 'Fetch Remote Config' first for real ones):");
                sb.AppendLine(Snippet("ads_enabled", new JValue(true)));
                sb.AppendLine(Snippet("coins_per_level", new JValue(50)));
                sb.AppendLine(Snippet("GameSettings", new JObject()));
            }

            sb.AppendLine();
            sb.AppendLine("TwiceRemoteConfig.OnUpdated += () => { /* re-apply when config changes */ };");
            sb.AppendLine("TwiceRemoteConfig.Fetch(); // manual refresh (also auto-fetched at boot)");
            Debug.Log(sb.ToString());
        }

        static string Snippet(string key, JToken val)
        {
            string id = Ident(key);
            switch (val.Type)
            {
                case JTokenType.Boolean: return $"bool {id} = TwiceRemoteConfig.GetBool(\"{key}\", false);";
                case JTokenType.Integer: return $"int {id} = TwiceRemoteConfig.GetInt(\"{key}\", 0);";
                case JTokenType.Float:   return $"float {id} = TwiceRemoteConfig.GetFloat(\"{key}\", 0f);";
                case JTokenType.String:  return $"string {id} = TwiceRemoteConfig.GetString(\"{key}\", \"\");";
                case JTokenType.Object:
                case JTokenType.Array:   return $"var {id} = TwiceRemoteConfig.GetJson<My{Pascal(key)}>(\"{key}\");  // define a [Serializable] class, or use GetRawJson(\"{key}\")";
                default:                 return $"string {id} = TwiceRemoteConfig.GetString(\"{key}\", \"\");";
            }
        }

        static string Ident(string key)
        {
            var sb = new StringBuilder();
            foreach (char c in key)
                sb.Append(char.IsLetterOrDigit(c) ? c : '_');
            string r = sb.ToString();
            if (r.Length == 0 || char.IsDigit(r[0])) r = "_" + r;
            return char.ToLowerInvariant(r[0]) + (r.Length > 1 ? r.Substring(1) : "");
        }

        static string Pascal(string key)
        {
            string id = Ident(key);
            return char.ToUpperInvariant(id[0]) + (id.Length > 1 ? id.Substring(1) : "");
        }
    }
}
