using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using nel;
using m2d;

namespace AICMenu
{
    [BepInPlugin("local.aicmenu", "AIC 中文作弊菜单", "0.2.3")]
    public class AICMenuPlugin : BaseUnityPlugin
    {
        private AICMenuBehaviour menu;
        private static bool hostMode;

        private void Awake()
        {
            menu = new AICMenuBehaviour();
            Logger.LogInfo("AICMenu plugin loaded. F8 / Fn+F8 toggles the menu.");
            Debug.Log("[AICMenu] plugin awake, menu created");
            try
            {
                var t = AccessTools.TypeByName("XX.ActiveDebugger");
                var m = t != null ? AccessTools.Method(t, "Start") : null;
                if (m != null)
                {
                    var h = new Harmony("local.aicmenu");
                    var post = new HarmonyMethod(typeof(AICMenuPlugin).GetMethod("OnActiveDebuggerStart", BindingFlags.Static | BindingFlags.NonPublic));
                    h.Patch(m, postfix: post);
                    File.WriteAllText("/tmp/aic_menu_hook_setup.txt", "patched " + m.DeclaringType + "::" + m.Name + " " + DateTime.Now.ToString("HH:mm:ss"));
                    Logger.LogInfo("Harmony patched XX.ActiveDebugger.Start");
                    try
                    {
                        var serType = AccessTools.TypeByName("m2d.SER");
                        var m2serType = AccessTools.TypeByName("nel.M2Ser");
                        var cureM = (m2serType != null && serType != null) ? AccessTools.Method(m2serType, "Cure", new[] { serType }) : null;
                        if (cureM != null)
                        {
                            var pre = new HarmonyMethod(typeof(AICMenuPlugin).GetMethod("StatusCurePrefix", BindingFlags.Static | BindingFlags.NonPublic));
                            h.Patch(cureM, prefix: pre);
                            Logger.LogInfo("Harmony patched nel.M2Ser.Cure for forced statuses");
                            try { File.AppendAllText("/tmp/aic_menu_hook_setup.txt", "\npatched M2Ser.Cure " + DateTime.Now.ToString("HH:mm:ss")); } catch { }
                        }
                        else Logger.LogError("nel.M2Ser.Cure not found");
                    }
                    catch (Exception ex2) { Logger.LogError("cure hook failed: " + ex2); }
                }
                else
                {
                    File.WriteAllText("/tmp/aic_menu_hook_setup.txt", "NOT FOUND ActiveDebugger.Start " + DateTime.Now.ToString("HH:mm:ss"));
                    Logger.LogError("XX.ActiveDebugger.Start not found");
                }
            }
            catch (Exception ex)
            {
                try { File.WriteAllText("/tmp/aic_menu_hook_setup.txt", "ERROR " + ex); } catch { }
                Logger.LogError("hook setup failed: " + ex);
            }
        }

        private static bool StatusCurePrefix(SER __0)
        {
            try
            {
                if (AICMenuBehaviour.IsStatusForced(__0))
                {
                    return false;
                }
            }
            catch { }
            return true;
        }

        private static void OnActiveDebuggerStart()
        {
            try
            {
                File.WriteAllText("/tmp/aic_menu_hook.txt", "hook " + DateTime.Now.ToString("HH:mm:ss"));
                if (hostMode) return;
                var go = new GameObject("AICMenuHost");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.AddComponent<AICMenuHost>();
                hostMode = true;
                Debug.Log("[AICMenu] host created from ActiveDebugger.Start postfix");
            }
            catch (Exception ex)
            {
                try { File.WriteAllText("/tmp/aic_menu_hook_error.txt", ex.ToString()); } catch { }
                Debug.LogError("[AICMenu] hook error: " + ex);
            }
        }

        private void Update()
        {
            if (!hostMode && menu != null) menu.Update();
        }

        private void OnGUI()
        {
            if (!hostMode && menu != null) menu.OnGUI();
        }
    }

    public class AICMenuHost : MonoBehaviour
    {
        private AICMenuBehaviour menu;

        private void Awake()
        {
            menu = new AICMenuBehaviour();
            try { File.WriteAllText("/tmp/aic_menu_host_awake.txt", "host awake " + DateTime.Now.ToString("HH:mm:ss")); } catch { }
            Debug.Log("[AICMenu] host awake");
        }

        private void Update()
        {
            if (menu != null) menu.Update();
        }

        private void OnGUI()
        {
            if (menu != null) menu.OnGUI();
        }
    }

    public class AICMenuBehaviour
    {
        private bool show;
        private int tab;
        private float uiScale = 1.6f;
        private Vector2 scroll;

        private string itemSearch = "";
        private int itemAmount = 1;
        private string mapSearch = "";
        private int mapPage;
        private bool mapOnlyNamed = true;
        private string mapCategory = "";
        private int statusLevel = 1;
        private int statusSeconds = 60;
        private static readonly Dictionary<SER, float> statusPins = new Dictionary<SER, float>();

        public static bool IsStatusForced(SER ser)
        {
            try { return statusPins.ContainsKey(ser); } catch { return false; }
        }

        private GUIStyle sLabel, sSmall, sTitle, sButton, sBox, sText, sError, sTabOn;
        private Font font;

        private static List<string> mapKeys;
        private static readonly Dictionary<string, string> mapNameCache = new Dictionary<string, string>();
        private static Type debugType;
        private static DateTime lastErrorLog;

        private const int MapPageSize = 18;

        private void EnsureStyles()
        {
            if (sLabel != null) return;
            font = Font.CreateDynamicFontFromOSFont(new string[] { "PingFang SC", "Hiragino Sans GB", "Heiti SC", "STHeiti", "Arial Unicode MS", "Arial" }, 16);
            if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 16);

            sLabel = new GUIStyle(GUI.skin.label) { font = font, fontSize = 15, wordWrap = true };
            sLabel.normal.textColor = Color.white;
            sSmall = new GUIStyle(sLabel) { fontSize = 13 };
            sTitle = new GUIStyle(sLabel) { fontSize = 24, fontStyle = FontStyle.Bold };
            sButton = new GUIStyle(GUI.skin.button) { font = font, fontSize = 14 };
            sBox = new GUIStyle(GUI.skin.box) { font = font, fontSize = 14, padding = new RectOffset(10, 10, 8, 8) };
            sBox.normal.textColor = Color.white;
            sText = new GUIStyle(GUI.skin.textField) { font = font, fontSize = 15 };
            sError = new GUIStyle(sLabel) { fontSize = 13 };
            sError.normal.textColor = new Color(1f, 0.45f, 0.45f);
            sTabOn = new GUIStyle(sButton);
            sTabOn.normal.textColor = Color.yellow;
            sTabOn.hover.textColor = Color.yellow;
        }

        private bool tickLogged;
        private bool guiLogged;

        public void Update()
        {
            try
            {
                if (!tickLogged)
                {
                    tickLogged = true;
                    Debug.Log("[AICMenu] update loop alive");
                    try { System.IO.File.WriteAllText("/tmp/aic_menu_tick.txt", "alive " + DateTime.Now.ToString("HH:mm:ss")); } catch { }
                }
                var kb = Keyboard.current;
                if (kb != null && kb.f8Key.wasPressedThisFrame)
                {
                    show = !show;
                    Debug.Log("[AICMenu] F8 toggled show=" + show);
                    try { System.IO.File.AppendAllText("/tmp/aic_menu_events.txt", "F8 show=" + show + " " + DateTime.Now.ToString("HH:mm:ss") + "\n"); } catch { }
                }
                TickStatusPins();
                if (show) ForceMenuCursor();
            }
            catch (Exception ex)
            {
                LogErrorOnce(ex);
            }
        }

        public void OnGUI()
        {
            if (!guiLogged)
            {
                guiLogged = true;
                try { System.IO.File.WriteAllText("/tmp/aic_menu_gui.txt", "gui " + DateTime.Now.ToString("HH:mm:ss")); } catch { }
            }
            if (!show) return;
            ForceMenuCursor();
            EnsureStyles();

            Matrix4x4 oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(uiScale, uiScale, 1f));
            float logicalW = Screen.width / uiScale;
            float logicalH = Screen.height / uiScale;
            float w = Mathf.Min(1180f, logicalW - 60f);
            float h = Mathf.Min(820f, logicalH - 70f);
            Rect area = new Rect((logicalW - w) / 2f, (logicalH - h) / 2f, w, h);
            Color old = GUI.color;
            GUI.color = new Color(0.055f, 0.065f, 0.09f, 0.97f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = old;

            GUILayout.BeginArea(new Rect(area.x + 16f, area.y + 10f, area.width - 32f, area.height - 20f));
            GUILayout.BeginHorizontal();
            GUILayout.Label("AIC 中文作弊菜单", sTitle, GUILayout.Width(320f), GUILayout.Height(36f));
            GUILayout.FlexibleSpace();
            GUILayout.Label("F8 / Fn+F8 开关", sSmall, GUILayout.Width(150f), GUILayout.Height(30f));
            if (GUILayout.Button("A−", sButton, GUILayout.Width(44f), GUILayout.Height(28f))) uiScale = Mathf.Max(1.0f, uiScale - 0.2f);
            if (GUILayout.Button("A+", sButton, GUILayout.Width(44f), GUILayout.Height(28f))) uiScale = Mathf.Min(2.6f, uiScale + 0.2f);
            if (GUILayout.Button("关闭", sButton, GUILayout.Width(80f), GUILayout.Height(28f))) show = false;
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            string[] tabs = { "基础", "物品", "任务", "传送", "状态" };
            for (int i = 0; i < tabs.Length; i++)
            {
                bool on = tab == i;
                if (GUILayout.Button((on ? "● " : "") + tabs[i], on ? sTabOn : sButton, GUILayout.Width(100f), GUILayout.Height(32f)))
                {
                    tab = i;
                    scroll = Vector2.zero;
                    if (tab == 3 && mapKeys == null) mapKeys = BuildMapKeys();
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);

            try
            {
                if (tab == 0) DrawBasic();
                else if (tab == 1) DrawItems();
                else if (tab == 2) DrawQuests();
                else if (tab == 3) DrawMaps();
                else DrawStatus();
            }
            catch (Exception ex)
            {
                GUILayout.Label("操作出错：" + ex.GetType().Name + ": " + ex.Message, sError);
                LogErrorOnce(ex);
            }
            GUILayout.EndArea();
            GUI.matrix = oldMatrix;
            DrawCursorMarker();
        }

        private static void ForceMenuCursor()
        {
            try
            {
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
            catch { }
        }

        private void DrawCursorMarker()
        {
            try
            {
                if (Mouse.current == null) return;
                Vector2 p = Mouse.current.position.ReadValue();
                float x = p.x;
                float y = Screen.height - p.y;
                Color old = GUI.color;
                GUI.color = new Color(1f, 0.25f, 0.25f, 0.95f);
                GUI.DrawTexture(new Rect(x - 10f, y - 1.5f, 20f, 3f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(x - 1.5f, y - 10f, 3f, 20f), Texture2D.whiteTexture);
                GUI.color = old;
            }
            catch { }
        }

        private void LogErrorOnce(Exception ex)
        {
            if ((DateTime.Now - lastErrorLog).TotalSeconds < 2) return;
            lastErrorLog = DateTime.Now;
            Debug.LogError("[AICMenu] " + ex);
        }

        private static NelM2DBase GetM2D()
        {
            try
            {
                return M2DBase.Instance as NelM2DBase;
            }
            catch
            {
                return null;
            }
        }

        private static PR GetPlayer(NelM2DBase m)
        {
            try
            {
                if (m == null) return null;
                return m.getPrNoel();
            }
            catch
            {
                return null;
            }
        }

        private static Type GetDebugType()
        {
            if (debugType != null) return debugType;
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var t = asm.GetType("XX.X");
                    if (t != null && t.GetField("DEBUGMIGHTY", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) != null)
                    {
                        debugType = t;
                        break;
                    }
                }
            }
            catch { }
            return debugType;
        }

        private static bool GetDebugFlag(string field)
        {
            try
            {
                var t = GetDebugType();
                if (t == null) return false;
                var f = t.GetField(field, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                return f != null && (bool)f.GetValue(null);
            }
            catch { return false; }
        }

        private static void SetDebugFlag(string field, bool val)
        {
            try
            {
                var t = GetDebugType();
                if (t == null) return;
                var f = t.GetField(field, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (f != null) f.SetValue(null, val);
            }
            catch (Exception ex)
            {
                Debug.LogError("[AICMenu] SetDebugFlag " + field + ": " + ex);
            }
        }

        private void DrawFlagButton(string label, string field)
        {
            bool on = GetDebugFlag(field);
            if (GUILayout.Button(label + "：" + (on ? "开" : "关"), sButton, GUILayout.Width(172f), GUILayout.Height(30f)))
                SetDebugFlag(field, !on);
        }

        private void DrawBasic()
        {
            var m = GetM2D();
            if (m == null)
            {
                GUILayout.Label("请先读取存档进入游戏，再按 F8 使用。", sLabel);
                return;
            }
            string map = "?";
            try { map = m.curMap != null ? m.curMap.key : "?"; } catch { }
            string mapName = GetMapDisplayName(map);
            GUILayout.Label("当前地图：" + (mapName.Length > 0 ? mapName + "  [" + map + "]" : map), sLabel);
            var pr = GetPlayer(m);
            if (pr != null)
            {
                GUILayout.Label("HP：" + (int)pr.get_hp() + " / " + (int)pr.get_maxhp() + "    MP：" + (int)pr.get_mp() + " / " + (int)pr.get_maxmp(), sLabel);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("回满 HP / MP", sButton, GUILayout.Width(150f), GUILayout.Height(30f)))
                {
                    int dh = (int)pr.get_maxhp() - (int)pr.get_hp();
                    int dm = (int)pr.get_maxmp() - (int)pr.get_mp();
                    if (dh > 0) pr.cureHp(dh);
                    if (dm > 0) pr.cureMp(dm);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(6f);
            GUILayout.Label("金币：" + CoinStorage.getCount(CoinStorage.CTYPE.GOLD), sLabel);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+1,000", sButton, GUILayout.Width(90f), GUILayout.Height(30f))) CoinStorage.addCount(1000, CoinStorage.CTYPE.GOLD);
            if (GUILayout.Button("+10,000", sButton, GUILayout.Width(90f), GUILayout.Height(30f))) CoinStorage.addCount(10000, CoinStorage.CTYPE.GOLD);
            if (GUILayout.Button("+100,000", sButton, GUILayout.Width(100f), GUILayout.Height(30f))) CoinStorage.addCount(100000, CoinStorage.CTYPE.GOLD);
            GUILayout.EndHorizontal();
            GUILayout.Space(8f);
            GUILayout.Label("调试开关（点击切换）：", sLabel);
            GUILayout.BeginHorizontal();
            DrawFlagButton("免伤", "DEBUGNODAMAGE");
            DrawFlagButton("攻击强化", "DEBUGMIGHTY");
            DrawFlagButton("全技能", "DEBUGALLSKILL");
            DrawFlagButton("虚弱", "DEBUGWEAK");
            DrawFlagButton("画廊解锁", "DEBUGALBUMUNLOCK");
            GUILayout.EndHorizontal();
            GUILayout.Space(8f);
            GUILayout.Label("提示：攻击强化/免伤/全技能已通过 _debug.txt 在启动时开启；这里改的是运行中的开关。", sSmall);
        }

        private static string SafeName(NelItem it)
        {
            if (it == null) return "?";
            try { return it.getLocalizedName(0) ?? it.key; } catch { return it.key; }
        }

        private void DrawItems()
        {
            var m = GetM2D();
            if (m == null)
            {
                GUILayout.Label("请先读取存档进入游戏。", sLabel);
                return;
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索物品：", sLabel, GUILayout.Width(80f));
            itemSearch = GUILayout.TextField(itemSearch, sText, GUILayout.Width(260f), GUILayout.Height(26f));
            if (GUILayout.Button("清空", sButton, GUILayout.Width(60f), GUILayout.Height(28f))) itemSearch = "";
            GUILayout.FlexibleSpace();
            GUILayout.Label("每次给予数量：", sLabel, GUILayout.Width(110f));
            if (GUILayout.Button("1", itemAmount == 1 ? sTabOn : sButton, GUILayout.Width(44f), GUILayout.Height(28f))) itemAmount = 1;
            if (GUILayout.Button("10", itemAmount == 10 ? sTabOn : sButton, GUILayout.Width(48f), GUILayout.Height(28f))) itemAmount = 10;
            if (GUILayout.Button("99", itemAmount == 99 ? sTabOn : sButton, GUILayout.Width(48f), GUILayout.Height(28f))) itemAmount = 99;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("给全部物品（各 1 个）", sButton, GUILayout.Width(200f), GUILayout.Height(30f)))
            {
                int n = 0;
                try
                {
                    foreach (KeyValuePair<string, NelItem> kv in NelItem.getWholeDictionary())
                    {
                        var it = kv.Value;
                        if (it == null || it.is_cache_item) continue;
                        m.IMNG.getItem(it, 1, 0, false);
                        n++;
                    }
                }
                catch (Exception ex) { Debug.LogError("[AICMenu] give all: " + ex); }
                Debug.Log("[AICMenu] gave all items x1: " + n);
            }
            GUILayout.EndHorizontal();

            scroll = GUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            int shown = 0;
            int total = 0;
            try
            {
                foreach (KeyValuePair<string, NelItem> kv in NelItem.getWholeDictionary())
                {
                    var it = kv.Value;
                    if (it == null) continue;
                    total++;
                    string nm = SafeName(it);
                    string q = itemSearch ?? "";
                    if (q.Length > 0 && kv.Key.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 && nm.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (q.Length == 0 && shown >= 100) continue;
                    shown++;
                    GUILayout.BeginHorizontal(sBox);
                    GUILayout.Label(nm + "   [" + kv.Key + "]", sLabel, GUILayout.Width(760f));
                    if (GUILayout.Button("给予 ×" + itemAmount, sButton, GUILayout.Width(100f), GUILayout.Height(26f)))
                    {
                        try { m.IMNG.getItem(it, itemAmount, 0, false); } catch (Exception ex) { Debug.LogError("[AICMenu] give: " + ex); }
                    }
                    GUILayout.EndHorizontal();
                }
            }
            catch (Exception ex)
            {
                GUILayout.Label("读取物品列表出错：" + ex.Message, sError);
                LogErrorOnce(ex);
            }
            if ((itemSearch ?? "").Length == 0) GUILayout.Label("共 " + total + " 个物品；未输入关键词时只显示前 100 个。", sSmall);
            else GUILayout.Label("匹配 " + shown + " 个物品。", sSmall);
            GUILayout.EndScrollView();
        }

        private static List<QuestTracker.QuestProgress> GetQuestProgressList(NelM2DBase m)
        {
            var res = new List<QuestTracker.QuestProgress>();
            if (m == null || m.QUEST == null) return res;
            try
            {
                var f = typeof(QuestTracker).GetField("AProg", BindingFlags.Instance | BindingFlags.NonPublic);
                if (f == null) return res;
                var en = f.GetValue(m.QUEST) as IEnumerable;
                if (en == null) return res;
                foreach (var o in en)
                {
                    var p = o as QuestTracker.QuestProgress;
                    if (p != null) res.Add(p);
                }
            }
            catch (Exception ex) { Debug.LogWarning("[AICMenu] quest list: " + ex.Message); }
            return res;
        }

        private static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            try { s = Regex.Replace(s, "<[^>]+>", ""); } catch { }
            s = s.Replace("\r", " ").Replace("\n", " ");
            if (s.Length > 220) s = s.Substring(0, 220) + "…";
            return s;
        }

        private static string QuestDest(QuestTracker.QuestProgress p)
        {
            try
            {
                var dep = p.Q.getDepert(p.phase);
                if (!string.IsNullOrEmpty(dep.real_map_target)) return dep.real_map_target;
                if (!string.IsNullOrEmpty(dep.map_key)) return dep.map_key;
                return dep.wm_key ?? "";
            }
            catch { return ""; }
        }

        private static void GiveQuestItems(NelM2DBase m, QuestTracker.QuestProgress p)
        {
            try
            {
                bool needNew;
                var targets = p.Q.getCollectTarget(p.phase, out needNew);
                if (targets == null) return;
                var have = p.getCollectedCount(p.phase);
                for (int j = 0; j < targets.Length; j++)
                {
                    var t = targets[j];
                    if (t == null || t.Data == null) continue;
                    int need = t.count;
                    int h = (have != null && j < have.Length) ? (int)have[j] : 0;
                    int missing = needNew ? need : Math.Max(0, need - h);
                    if (missing > 0) m.IMNG.getItem(t.Data, missing, t.grade, false);
                }
            }
            catch (Exception ex) { Debug.LogError("[AICMenu] GiveQuestItems: " + ex); }
        }

        private void DrawQuests()
        {
            var m = GetM2D();
            if (m == null)
            {
                GUILayout.Label("请先读取存档进入游戏。", sLabel);
                return;
            }
            var list = GetQuestProgressList(m);
            GUILayout.BeginHorizontal();
            GUILayout.Label("当前任务：" + list.Count + " 个（来自 QuestTracker.AProg）", sLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("刷新", sButton, GUILayout.Width(70f), GUILayout.Height(26f))) { }
            GUILayout.EndHorizontal();

            scroll = GUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            int shown = 0;
            foreach (var p in list)
            {
                if (p == null || p.Q == null) continue;
                if (shown++ >= 40) break;
                string key = p.Q.key;
                int phase = p.phase;
                string desc = "";
                try { desc = Clean(p.Q.getDescription(phase)); } catch { }
                string dest = QuestDest(p);
                bool finished = p.finished;
                bool aborted = p.aborted;

                GUILayout.BeginVertical(sBox);
                GUILayout.BeginHorizontal();
                GUILayout.Label((p.Q.categ == QuestTracker.CATEG.MAIN ? "【主线】" : "【支线】") + key + "  阶段 " + phase + (aborted ? "  已放弃" : (finished ? "  已完成" : (p.tracking ? "  追踪中" : ""))), sLabel, GUILayout.Width(800f));
                if (GUILayout.Button("传送至目的地", sButton, GUILayout.Width(130f), GUILayout.Height(28f)))
                {
                    if (!string.IsNullOrEmpty(dest) && TeleportToMap(dest)) show = false;
                }
                GUILayout.EndHorizontal();
                if (desc.Length > 0) GUILayout.Label(desc, sLabel);
                GUILayout.Label("目的地地图：" + (string.IsNullOrEmpty(dest) ? "（无）" : dest), sSmall);

                bool needNew;
                NelItemEntry[] targets = null;
                try { targets = p.Q.getCollectTarget(phase, out needNew); } catch { }
                ushort[] haveArr = null;
                try { haveArr = p.getCollectedCount(phase); } catch { }
                if (targets != null && targets.Length > 0)
                {
                    string line = "所需物品：";
                    for (int j = 0; j < targets.Length; j++)
                    {
                        var t = targets[j];
                        if (t == null) continue;
                        string nm = SafeName(t.Data);
                        int h = (haveArr != null && j < haveArr.Length) ? (int)haveArr[j] : 0;
                        line += nm + " ×" + t.count + "（已收集 " + h + "）；";
                    }
                    GUILayout.Label(line, sLabel);
                    if (GUILayout.Button("给齐该任务所需物品", sButton, GUILayout.Width(200f), GUILayout.Height(30f)))
                        GiveQuestItems(m, p);
                }
                else
                {
                    GUILayout.Label("该阶段没有收集类物品目标。", sSmall);
                }
                GUILayout.EndVertical();
            }
            GUILayout.EndScrollView();
        }

        private static readonly int[] EffectMaxLevels = new int[]
        {
            /*0 */ 0,  /*1 */ 0,  /*2 */ 1,  /*3 */ 2,  /*4 */ 1,  /*5 */ 2,  /*6 */ 0,  /*7 */ 2,
            /*8 */ 0,  /*9 */ 0,  /*10*/ 0,  /*11*/ 0,  /*12*/ 1,  /*13*/ 0,  /*14*/ 1,  /*15*/ 0,
            /*16*/ 0,  /*17*/ 0,  /*18*/ 0,  /*19*/ 0,  /*20*/ 0,  /*21*/ 0,  /*22*/ 0,  /*23*/ 0,
            /*24*/ 0,  /*25*/ 99, /*26*/ 0,  /*27*/ 0,  /*28*/ 2,  /*29*/ 2,  /*30*/ 8,  /*31*/ 0,
            /*32*/ 8,  /*33*/ 0,  /*34*/ 98, /*35*/ 3,  /*36*/ 0,  /*37*/ 1,  /*38*/ 0,  /*39*/ 0,
            /*40*/ 0,  /*41*/ 4,  /*42*/ 4,  /*43*/ 0
        };

        private static bool SafeLevelCheck(M2SerItem item, int addLevel, int maxLevel)
        {
            if (item == null) return false;
            try
            {
                var t = typeof(M2SerItem);
                var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                var mi3 = t.GetMethod("LevelCheck", flags, null, new[] { typeof(int), typeof(int), typeof(bool) }, null);
                if (mi3 != null) return (bool)mi3.Invoke(item, new object[] { addLevel, maxLevel, false });
                var mi2 = t.GetMethod("LevelCheck", flags, null, new[] { typeof(int), typeof(int) }, null);
                if (mi2 != null) return (bool)mi2.Invoke(item, new object[] { addLevel, maxLevel });
            }
            catch (Exception ex) { Debug.LogWarning("[AICMenu] LevelCheck: " + ex.Message); }
            return false;
        }

        private void ApplyStatus(PR pr, SER ser, int level, int seconds)
        {
            try
            {
                if (pr == null || pr.Ser == null) return;
                int id = (int)ser;
                int maxLevel = (id >= 0 && id < EffectMaxLevels.Length) ? EffectMaxLevels[id] : 0;
                int target = Mathf.Clamp(level, 1, maxLevel + 1) - 1;
                int addMaxLevel = (ser == SER.ORGASM_AFTER) ? target : maxLevel;
                int frames = seconds > 0 ? seconds * 60 : -1;
                var item = pr.Ser.Add(ser, frames, addMaxLevel, false);
                if (item != null)
                {
                    for (int i = 0; i < 300 && item.level < target; i++) SafeLevelCheck(item, 1, maxLevel);
                    if (seconds > 0)
                    {
                        statusPins[ser] = Time.time + seconds;
                        if (item.maxt < frames) item.maxt = frames;
                    }
                }
            }
            catch (Exception ex) { Debug.LogError("[AICMenu] ApplyStatus " + ser + ": " + ex); }
        }

        // Several status listeners hard-code SI.maxt in init() (e.g. HP_REDUCE=52 frames, WORM_TRAPPED=10),
        // ignoring the duration passed to Add. Keep the chosen duration by bumping maxt while the status is alive.
        private void TickStatusPins()
        {
            if (statusPins.Count == 0) return;
            try
            {
                var m = GetM2D();
                if (m == null) return;
                var pr = GetPlayer(m);
                if (pr == null || pr.Ser == null) return;
                List<SER> remove = null;
                List<SER> cure = null;
                foreach (var kv in statusPins)
                {
                    var item = pr.Ser.Find(kv.Key);
                    float remain = kv.Value - Time.time;
                    if (remain <= 0f)
                    {
                        if (remove == null) remove = new List<SER>();
                        remove.Add(kv.Key);
                        if (item != null && item.isActive())
                        {
                            if (cure == null) cure = new List<SER>();
                            cure.Add(kv.Key);
                        }
                        continue;
                    }
                    if (item == null || !item.isActive())
                    {
                        if (remove == null) remove = new List<SER>();
                        remove.Add(kv.Key);
                        continue;
                    }
                    int frames = Mathf.Max(1, Mathf.CeilToInt(remain * 60f));
                    if (item.maxt < frames) item.maxt = frames;
                }
                if (remove != null) foreach (var s in remove) statusPins.Remove(s);
                if (cure != null) foreach (var s in cure) { try { pr.Ser.Cure(s); } catch { } }
            }
            catch (Exception ex) { Debug.LogWarning("[AICMenu] status pin: " + ex.Message); }
        }

        private void DrawStatus()
        {
            var m = GetM2D();
            if (m == null) { GUILayout.Label("请先读取存档进入游戏。", sLabel); return; }
            var pr = GetPlayer(m);
            if (pr == null || pr.Ser == null) { GUILayout.Label("未找到角色的状态系统。", sLabel); return; }

            GUILayout.Label("给角色施加状态效果（页面列出游戏全部 SER 状态，名称使用游戏本地化）：", sLabel);
            GUILayout.BeginHorizontal();
            GUILayout.Label("等级：", sLabel, GUILayout.Width(50f));
            for (int lv = 1; lv <= 5; lv++)
            {
                bool on = statusLevel == lv;
                if (GUILayout.Button((on ? "● " : "") + "Lv." + lv, on ? sTabOn : sButton, GUILayout.Width(64f), GUILayout.Height(26f))) statusLevel = lv;
            }
            if (GUILayout.Button("最高", statusLevel == 99 ? sTabOn : sButton, GUILayout.Width(60f), GUILayout.Height(26f))) statusLevel = 99;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("时长：", sLabel, GUILayout.Width(50f));
            int[] secs = { 10, 30, 60, 300 };
            foreach (int s in secs)
            {
                bool on = statusSeconds == s;
                if (GUILayout.Button((on ? "● " : "") + s + "秒", on ? sTabOn : sButton, GUILayout.Width(70f), GUILayout.Height(26f))) statusSeconds = s;
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("清除全部状态", sButton, GUILayout.Width(130f), GUILayout.Height(26f)))
            {
                statusPins.Clear();
                try { pr.Ser.CureAll(); } catch (Exception ex) { Debug.LogError("[AICMenu] CureAll: " + ex); }
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);

            scroll = GUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            foreach (SER ser in Enum.GetValues(typeof(SER)))
            {
                if (ser == SER.__TEMPORARY_REMOVED || ser == SER.__MAX) continue;
                int id = (int)ser;
                string key = ser.ToString();
                string name = key;
                try { string loc = XX.TX.Get("SerTitle_" + key.ToLowerInvariant(), ""); if (!string.IsNullOrEmpty(loc)) name = loc; } catch { }
                int maxLv = (id >= 0 && id < EffectMaxLevels.Length) ? EffectMaxLevels[id] : 0;
                GUILayout.BeginHorizontal(sBox);
                GUILayout.Label(name + "    [" + key + "]" + (maxLv > 0 ? ("    最高 Lv." + (maxLv + 1)) : "    无等级"), sLabel, GUILayout.Width(700f));
                if (GUILayout.Button("施加", sButton, GUILayout.Width(70f), GUILayout.Height(28f))) ApplyStatus(pr, ser, statusLevel, statusSeconds);
                if (GUILayout.Button("移除", sButton, GUILayout.Width(60f), GUILayout.Height(28f)))
                {
                    statusPins.Remove(ser);
                    try { pr.Ser.Cure(ser); } catch (Exception ex) { Debug.LogError("[AICMenu] Cure " + ser + ": " + ex); }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.Label("提示：施加后会在选定时长内保持：补足被写死的 maxt，并拦截游戏通过 Cure 清掉该状态；到时或手动移除才解除。", sSmall);
        }

        private static List<string> BuildMapKeys()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var m = GetM2D();
            if (m != null)
            {
                try
                {
                    var mapObj = m.getMapObject();
                    if (mapObj != null)
                    {
                        foreach (var pair in mapObj)
                        {
                            string key = pair.Key;
                            var map = pair.Value;
                            if (string.IsNullOrEmpty(key) || key.StartsWith("_")) continue;
                            if (map != null && (map.is_submap || map.is_whole)) continue;
                            set.Add(key);
                        }
                    }
                }
                catch (Exception ex) { Debug.LogWarning("[AICMenu] mapObj: " + ex.Message); }
            }
            try
            {
                string p = Path.Combine(Application.streamingAssetsPath, "m2d", "__m2d_list.dat");
                if (File.Exists(p))
                {
                    foreach (var raw in File.ReadAllLines(p))
                    {
                        string k = (raw ?? "").Trim();
                        if (k.Length > 0 && !k.StartsWith("_")) set.Add(k);
                    }
                }
            }
            catch (Exception ex) { Debug.LogWarning("[AICMenu] m2d list: " + ex.Message); }
            var list = new List<string>(set);
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        private static string GetMapDisplayName(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            string name;
            if (mapNameCache.TryGetValue(key, out name)) return name;
            name = "";
            try
            {
                name = XX.TX.Get("MAP_" + key, "");
                if (name == "MAP_" + key) name = "";
            }
            catch { name = ""; }
            if (name == null) name = "";
            mapNameCache[key] = name;
            return name;
        }

        private void DrawMaps()
        {
            var m = GetM2D();
            if (m == null)
            {
                GUILayout.Label("请先读取存档进入游戏。", sLabel);
                return;
            }
            if (mapKeys == null) mapKeys = BuildMapKeys();

            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索地名 / key：", sLabel, GUILayout.Width(115f));
            mapSearch = GUILayout.TextField(mapSearch, sText, GUILayout.Width(260f), GUILayout.Height(26f));
            if (GUILayout.Button("清空", sButton, GUILayout.Width(60f), GUILayout.Height(28f))) { mapSearch = ""; mapPage = 0; }
            if (GUILayout.Button("刷新", sButton, GUILayout.Width(60f), GUILayout.Height(28f))) { mapKeys = BuildMapKeys(); mapPage = 0; }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(mapOnlyNamed ? "显示全部地图" : "只看有中文地名", sButton, GUILayout.Width(140f), GUILayout.Height(26f)))
            {
                mapOnlyNamed = !mapOnlyNamed;
                mapPage = 0;
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            string[] catLabels = { "全部", "城镇", "森林", "学校", "山岳", "家" };
            string[] catKeys = { "", "city", "forest", "school", "mount", "house" };
            for (int i = 0; i < catLabels.Length; i++)
            {
                bool on = mapCategory == catKeys[i];
                if (GUILayout.Button((on ? "● " : "") + catLabels[i], on ? sTabOn : sButton, GUILayout.Width(62f), GUILayout.Height(26f)))
                {
                    mapCategory = catKeys[i];
                    mapPage = 0;
                }
            }
            GUILayout.EndHorizontal();

            var filtered = new List<string>();
            string q = mapSearch ?? "";
            foreach (var k in mapKeys)
            {
                if (mapCategory.Length > 0 && !k.StartsWith(mapCategory + "_", StringComparison.OrdinalIgnoreCase)) continue;
                string nm = GetMapDisplayName(k);
                if (mapOnlyNamed && nm.Length == 0) continue;
                if (q.Length > 0 && k.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 && nm.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                filtered.Add(k);
            }
            filtered.Sort(delegate(string a, string b)
            {
                string na = GetMapDisplayName(a); if (na.Length == 0) na = a;
                string nb = GetMapDisplayName(b); if (nb.Length == 0) nb = b;
                int c = string.Compare(na, nb, StringComparison.CurrentCulture);
                return c != 0 ? c : string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
            });

            int pages = Math.Max(1, (filtered.Count + MapPageSize - 1) / MapPageSize);
            if (mapPage >= pages) mapPage = pages - 1;
            if (mapPage < 0) mapPage = 0;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("上一页", sButton, GUILayout.Width(70f), GUILayout.Height(26f))) mapPage--;
            GUILayout.Label("第 " + (mapPage + 1) + " / " + pages + " 页   共 " + filtered.Count + " 张", sLabel, GUILayout.Width(220f));
            if (GUILayout.Button("下一页", sButton, GUILayout.Width(70f), GUILayout.Height(26f))) mapPage++;
            GUILayout.EndHorizontal();

            scroll = GUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            int start = mapPage * MapPageSize;
            for (int i = start; i < Math.Min(filtered.Count, start + MapPageSize); i++)
            {
                string k = filtered[i];
                string nm = GetMapDisplayName(k);
                GUILayout.BeginHorizontal(sBox);
                GUILayout.Label(nm.Length > 0 ? nm + "    [" + k + "]" : k, sLabel, GUILayout.Width(780f));
                if (GUILayout.Button("传送", sButton, GUILayout.Width(80f), GUILayout.Height(28f)))
                {
                    if (TeleportToMap(k)) show = false;
                }
                GUILayout.EndHorizontal();
            }
            if (filtered.Count == 0) GUILayout.Label("没有匹配的地图。可切换分类，或点击「显示全部地图」。", sLabel);
            GUILayout.EndScrollView();
        }

        private static bool TeleportToMap(string mapKey)
        {
            if (string.IsNullOrEmpty(mapKey)) return false;
            try
            {
                Type evType = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    evType = asm.GetType("evt.EV");
                    if (evType != null) break;
                }
                if (evType == null) { Debug.LogError("[AICMenu] evt.EV not found"); return false; }
                var flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                foreach (var mi in evType.GetMethods(flags))
                {
                    if (mi.Name != "stack") continue;
                    var ps = mi.GetParameters();
                    object[] args = null;
                    if (ps.Length == 5 && ps[0].ParameterType == typeof(string) && ps[1].ParameterType == typeof(int) && ps[2].ParameterType == typeof(int) && ps[3].ParameterType == typeof(string[]))
                        args = new object[] { "_DEBUG_GOTO_MAP", 0, -1, new string[] { mapKey }, null };
                    else if (ps.Length == 4 && ps[0].ParameterType == typeof(string) && ps[1].ParameterType == typeof(int) && ps[2].ParameterType == typeof(int) && ps[3].ParameterType == typeof(string[]))
                        args = new object[] { "_DEBUG_GOTO_MAP", 0, -1, new string[] { mapKey } };
                    if (args == null) continue;
                    try
                    {
                        mi.Invoke(null, args);
                        Debug.Log("[AICMenu] goto map: " + mapKey);
                        return true;
                    }
                    catch (Exception ex) { Debug.LogError("[AICMenu] goto map invoke: " + ex); }
                }
                Debug.LogError("[AICMenu] evt.EV.stack not found");
            }
            catch (Exception ex) { Debug.LogError("[AICMenu] TeleportToMap: " + ex); }
            return false;
        }
    }
}
