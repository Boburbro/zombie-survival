using System.Collections;
using Unity.Netcode;
using UnityEngine;
using ZombieSurvival.Inventory;
using ZombieSurvival.Network;
using ZombieSurvival.Player;
using ZombieSurvival.WaveSystem;
using ZombieSurvival.Zombies;

namespace ZombieSurvival.Core
{
    /// <summary>
    /// Dasturchi uchun avtomatik tutun-sinov (smoke test). Faqat ZS_SMOKE=1 muhit o'zgaruvchisi bilan ishga tushadi.
    /// Yakka o'yinni boshlaydi, to'lqin/zombi/buyum tizimlari ishlayotganini va xatosiz o'tishini log'ga yozadi.
    /// Oddiy o'yinda hech narsa qilmaydi.
    /// </summary>
    public static class SmokeTest
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            string mode = System.Environment.GetEnvironmentVariable("ZS_SMOKE");
            if (string.IsNullOrEmpty(mode)) return;
            var go = new GameObject("SmokeTest");
            Object.DontDestroyOnLoad(go);
            var runner = go.AddComponent<Runner>();
            if (mode == "host") runner.StartCoroutine(runner.RunHost());
            else if (mode == "client") runner.StartCoroutine(runner.RunClient());
            else if (mode == "ui") runner.StartCoroutine(runner.RunUi());
            else if (mode == "map") runner.StartCoroutine(runner.RunMap());
            else if (mode == "melee") runner.StartCoroutine(runner.RunMelee());
            else if (mode == "shots") runner.StartCoroutine(runner.RunShots());
            else runner.StartCoroutine(runner.Run());
        }

        class Runner : MonoBehaviour
        {
            int errors;

            void OnEnable() => Application.logMessageReceived += OnLog;
            void OnDisable() => Application.logMessageReceived -= OnLog;

            void OnLog(string msg, string stack, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                {
                    errors++;
                    Debug.Log("[Smoke] ERROR SEEN: " + msg);
                }
            }

            public IEnumerator Run()
            {
                Debug.Log("[Smoke] start");
                float t = 0f;
                while (NetworkManagerController.Instance == null && t < 10f) { t += Time.unscaledDeltaTime; yield return null; }
                Check(NetworkManagerController.Instance != null, "NetworkManagerController bor");

                bool hosted = NetworkManagerController.Instance.StartHost(7791); // boshqa sinovlar bilan bir vaqtda ishlashi uchun
                Check(hosted, "Host ishga tushdi");
                Check(SessionManager.Instance != null, "SessionManager paydo bo'ldi");
                SessionManager.Instance.StartSolo();

                t = 0f;
                while ((PlayerController.Local == null || GameManager.Instance == null) && t < 30f) { t += Time.unscaledDeltaTime; yield return null; }
                Check(PlayerController.Local != null, "Mahalliy o'yinchi paydo bo'ldi");
                Check(GameManager.Instance != null, "GameManager paydo bo'ldi");
                Check(ItemPickup.All.Count == 21, $"Buyumlar soni 21 (haqiqiy: {ItemPickup.All.Count})");
                Check(WaveManager.Instance != null, "WaveManager bor");

                // Birinchi to'lqin va zombilarni kutamiz.
                bool sawZombies = false;
                for (float e = 0; e < 60f; e += 1f)
                {
                    var wm = WaveManager.Instance;
                    Debug.Log($"[Smoke] t={e:0} phase={wm.Phase.Value} wave={wm.Wave.Value} zombies={ZombieAI.AliveCount} left={wm.ZombiesLeft.Value} hp={PlayerController.Local.GetComponent<PlayerHealth>().Health.Value:0}");
                    if (ZombieAI.AliveCount > 0) sawZombies = true;
                    if (sawZombies && e > 38f) break;
                    yield return new WaitForSeconds(1f);
                }
                Check(sawZombies, "Zombilar paydo bo'ldi");

                // Zombilarni o'ldirish: o'lim va despawn
                int before = ZombieAI.AliveCount;
                var local = PlayerController.Local.OwnerClientId;
                foreach (var z in new System.Collections.Generic.List<ZombieAI>(ZombieAI.All))
                    z.ServerTakeDamage(9999f, local);
                yield return new WaitForSeconds(0.5f);
                Check(ZombieAI.AliveCount == 0, $"Hamma zombi o'ldi (oldin {before})");
                var stats = PlayerController.Local.GetComponent<PlayerStats>();
                Check(stats.Kills.Value == before, $"Kills hisoblandi ({stats.Kills.Value}/{before})");

                // Hamma buyumga yurib borish mumkinmi va har biri o'z hududidami
                int unreachable = 0;
                foreach (var it in ItemPickup.All)
                {
                    var path = new UnityEngine.AI.NavMeshPath();
                    bool a = UnityEngine.AI.NavMesh.SamplePosition(it.transform.position, out var to, 2f, UnityEngine.AI.NavMesh.AllAreas);
                    bool b = UnityEngine.AI.NavMesh.SamplePosition(SurvivalSceneRefs.Instance.playerSpawns[0].position, out var from, 3f, UnityEngine.AI.NavMesh.AllAreas);
                    if (!a || !b || !UnityEngine.AI.NavMesh.CalculatePath(from.position, to.position, UnityEngine.AI.NavMesh.AllAreas, path) || path.status != UnityEngine.AI.NavMeshPathStatus.PathComplete)
                    { unreachable++; Debug.Log($"[Smoke] yo'l yo'q: {it.Kind} {it.transform.position}"); }
                    var v = new Vector2(it.transform.position.x, it.transform.position.z);
                    if (it.Kind == ItemKind.Keycard) Check(SurvivalSceneRefs.Zones.grave.Contains(v), "Kalit karta qabristonda");
                    if (it.Kind == ItemKind.Battery) Check(SurvivalSceneRefs.Zones.yards[0].Contains(v) || SurvivalSceneRefs.Zones.yards[1].Contains(v), "Batareya hovlida");
                }
                Check(unreachable == 0, $"Hamma buyumga yo'l bor ({unreachable} ta yetib bo'lmaydi)");

                // Yakka o'yinda yordam beradigan odam yo'q: darhol halok bo'ladi va o'yin tugaydi
                var health = PlayerController.Local.GetComponent<PlayerHealth>();
                health.TakeDamage(500f);
                yield return new WaitForSeconds(0.3f);
                Check(health.IsDead.Value && !health.IsDown.Value, "Yakka o'yinchi halok bo'ldi");
                yield return WaitFor(() => GameManager.Instance.State.Value == GameState.Defeat, 8f);
                Check(GameManager.Instance.State.Value == GameState.Defeat, "O'yin mag'lubiyat bilan tugadi");

                Debug.Log($"[Smoke] RESULT errors={errors}");
                Debug.Log(errors == 0 ? "[Smoke] DONE OK" : "[Smoke] DONE WITH ERRORS");
#if UNITY_EDITOR
                UnityEditor.EditorApplication.Exit(errors == 0 ? 0 : 2);
#else
                Application.Quit(errors == 0 ? 0 : 2);
#endif
            }

            // ------------------------------------------------ Skrinshotlar (grafikali build kerak)

            IEnumerator Shot(string name)
            {
                string dir = System.Environment.GetEnvironmentVariable("ZS_SHOTS_DIR") ?? ".";
                System.IO.Directory.CreateDirectory(dir);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, name + ".png"));
                yield return new WaitForSeconds(0.6f);
                Debug.Log("[Smoke] shot " + name);
            }

            static void Teleport(Vector3 pos, Vector3 lookAt)
            {
                var p = PlayerController.Local;
                var cc = p.GetComponent<CharacterController>();
                cc.enabled = false;
                p.transform.position = pos;
                Vector3 d = lookAt - pos; d.y = 0f;
                if (d.sqrMagnitude > 0.01f) p.transform.rotation = Quaternion.LookRotation(d);
                cc.enabled = true;
                p.SetPitch(2f);
            }

            public IEnumerator RunShots()
            {
                yield return WaitFor(() => NetworkManagerController.Instance != null, 10f);
                yield return new WaitForSeconds(2f);
                yield return Shot("01_main_menu");

                NetworkManagerController.Instance.StartHost();
                SessionManager.Instance.GoToLobby();
                yield return new WaitForSeconds(3f);
                yield return Shot("02_lobby");

                SessionManager.Instance.StartGame();
                yield return WaitFor(() => PlayerController.Local != null && GameManager.Instance != null, 30f);
                yield return new WaitForSeconds(2f);
                var spawnPos = PlayerController.Local.transform.position; var spawnFwd = PlayerController.Local.transform.forward;
                Debug.Log($"[Smoke] AUDIO gun={ZombieSurvival.Audio.ProceduralAudio.Gunshot.name} hit={ZombieSurvival.Audio.ProceduralAudio.Hit.name} growl={ZombieSurvival.Audio.ProceduralAudio.Growl.name} step={(ZombieSurvival.Audio.ProceduralAudio.Step != null ? ZombieSurvival.Audio.ProceduralAudio.Step.name : "yo'q")} rain={(ZombieSurvival.Audio.ProceduralAudio.Rain != null)} amb={(ZombieSurvival.Audio.ProceduralAudio.Ambience != null)}");
                yield return Shot("03_game_spawn");

                // Generator va boshpana
                var refs = SurvivalSceneRefs.Instance;
                // Diagnostika: buzilgan (pushti) shaderlar
                foreach (var rr in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    foreach (var mm in rr.sharedMaterials)
                        if (mm == null || mm.shader == null || !mm.shader.isSupported || mm.shader.name.Contains("Error"))
                        {
                            string path = rr.name; var tr = rr.transform.parent; int dd = 0;
                            while (tr != null && dd++ < 4) { path = tr.name + "/" + path; tr = tr.parent; }
                            Debug.Log("[Smoke] PINK: " + path + " mat=" + (mm != null ? mm.name + " shader=" + (mm.shader != null ? mm.shader.name : "null") : "null"));
                        }
                Teleport(refs.generatorPoint.position + new Vector3(4f, 0.1f, -3f), refs.generatorPoint.position);
                yield return new WaitForSeconds(1f);
                yield return Shot("04_generator");
                Teleport(refs.generatorPoint.position + new Vector3(-4f, 0.1f, 2f), refs.generatorPoint.position + Vector3.up);
                yield return new WaitForSeconds(1f);
                yield return Shot("04b_room");

                // Zombilarni chaqiramiz
                WaveManager.Instance.Countdown.Value = 1f;
                yield return WaitFor(() => ZombieAI.AliveCount >= 3, 30f);
                yield return new WaitForSeconds(6f);
                var me = PlayerController.Local.transform.position;
                ZombieAI nearest = null; float best = 1e9f;
                foreach (var z in ZombieAI.All) { float d = (z.transform.position - me).sqrMagnitude; if (d < best) { best = d; nearest = z; } }
                if (nearest != null)
                {
    Teleport(spawnPos, spawnPos + spawnFwd * 5f);
                    var ag = nearest.GetComponent<UnityEngine.AI.NavMeshAgent>();
                    if (ag != null && ag.enabled) ag.Warp(spawnPos + spawnFwd * 6f + PlayerController.Local.transform.right * 0.8f);
                    yield return null;
                    yield return new WaitForSeconds(0.6f);
                    foreach (var z in ZombieAI.All)
                    {
                        var rr = z.GetComponentsInChildren<Renderer>();
                        if (rr.Length == 0) continue;
                        var bb = rr[0].bounds; foreach (var r in rr) bb.Encapsulate(r.bounds);
                        Debug.Log($"[Smoke] ZB: size={bb.size} dist={Vector3.Distance(Camera.main.transform.position, bb.center):0.0} scale={z.transform.lossyScale} children={z.transform.childCount}");
                    }
                    if (System.Environment.GetEnvironmentVariable("ZS_HIDEZ") == "1") foreach (var z in ZombieAI.All) foreach (var r in z.GetComponentsInChildren<Renderer>()) r.enabled = false;
                    if (System.Environment.GetEnvironmentVariable("ZS_NOANIM") == "1") foreach (var z in ZombieAI.All) foreach (var a in z.GetComponentsInChildren<Animator>()) a.enabled = false;
                    yield return Shot("05_zombies");
                    nearest.ServerTakeDamage(9999f, 0);
                    yield return new WaitForSeconds(0.5f);
                    Debug.Log($"[Smoke] DEATH t=0.5 pos={nearest.transform.position} modelY={nearest.transform.GetChild(0).position.y:0.00}");
                    yield return Shot("05b_death_a");
                    yield return new WaitForSeconds(2.5f);
                    Debug.Log($"[Smoke] DEATH t=3 pos={nearest.transform.position} modelY={nearest.transform.GetChild(0).position.y:0.00}");
                    yield return Shot("05c_death_b");
                }

                // Kechki ko'cha / xarobalar
                Teleport(new Vector3(-6f, 0.1f, -28f), new Vector3(-6f, 0f, -60f));
                yield return new WaitForSeconds(1f);
                yield return Shot("06_street");

                // Evakuatsiya maydoni
                GameManager.Instance.GeneratorOn.Value = true;
                GameManager.Instance.HasKeycard.Value = true;
                WaveManager.Instance.AllWavesDone.Value = true;
                yield return new WaitForSeconds(1.5f);
                var evac = refs.evacPoint.position;
                Teleport(evac + new Vector3(-16f, 0.1f, -16f), evac);
                yield return new WaitForSeconds(1.5f);
                yield return Shot("07_evac");

                // Uylar va ko'cha yaqindan
                Teleport(new Vector3(7f, 0.1f, 14f), new Vector3(15f, 4f, 34f));
                yield return new WaitForSeconds(1f);
                yield return Shot("09_houses");
                Teleport(new Vector3(-3f, 0.1f, -22f), new Vector3(-3f, 1.5f, -60f));
                yield return new WaitForSeconds(1f);
                yield return Shot("10_road");
                Teleport(new Vector3(-44f, 0.1f, -40f), new Vector3(-50f, 1f, -52f));
                yield return new WaitForSeconds(1f);
                { var pc = Player.PlayerController.Local != null ? Player.PlayerController.Local.GetComponent<Player.PlayerCombat>() : null;
                  if (pc != null) { pc.DebugSlot(2); yield return new WaitForSeconds(0.8f); yield return Shot("11b_axe"); pc.DebugSlot(1); } }
                yield return Shot("11_graveyard");
                var hudUi = FindAnyObjectByType<ZombieSurvival.UI.HudUI>();
                if (hudUi != null) { hudUi.DebugMapFull(true); yield return new WaitForSeconds(0.5f); yield return Shot("12_fullmap"); hudUi.DebugMapFull(false); }

                // Havodan ko'rinish (xarita tuzilishini tekshirish uchun)
                var camGo = new GameObject("AerialCam");
                var ac = camGo.AddComponent<Camera>();
                ac.depth = 100f; ac.fieldOfView = 60f; ac.nearClipPlane = 1f; ac.farClipPlane = 500f;
                ac.clearFlags = CameraClearFlags.SolidColor; ac.backgroundColor = Color.black;
                camGo.transform.position = new Vector3(0f, 125f, 0f);
                camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                yield return new WaitForSeconds(0.7f);
                yield return Shot("08_aerial");

                Application.Quit(0);
            }

            // ------------------------------------------------ Interfeys: har ekran surati va klaviatura tanlovi

            static bool HasFocus()
            {
                var es = UnityEngine.EventSystems.EventSystem.current;
                return es != null && es.currentSelectedGameObject != null && es.currentSelectedGameObject.activeInHierarchy;
            }

            public IEnumerator RunUi()
            {
                yield return WaitFor(() => NetworkManagerController.Instance != null, 10f);
                var menu = FindAnyObjectByType<ZombieSurvival.UI.MainMenuUI>();
                Check(menu != null, "Menyu bor");
                yield return new WaitForSeconds(0.5f);
                string[] names = { "ui1_menu", "ui2_multi", "ui3_settings", "ui4_how" };
                for (int i = 0; i < names.Length; i++)
                {
                    menu.DebugShow(i); yield return null;
                    Check(HasFocus(), names[i] + ": tanlangan tugma bor");
                    yield return new WaitForSeconds(0.25f);
                    yield return Shot(names[i]);
                }
                Check(ZombieSurvival.Audio.MenuMusic.IsPlaying == ZombieSurvival.Audio.MenuMusic.HasSong, "Menyu musiqasi: fayl bo'lsa chalinadi, bo'lmasa yo'q");
                NetworkManagerController.Instance.StartHost(7790); // tarmoq testi bilan bir vaqtda ishlashi uchun boshqa port
                SessionManager.Instance.GoToLobby();
                yield return new WaitForSeconds(2f);
                Check(HasFocus(), "Lobbi: tanlangan tugma bor");
                yield return Shot("ui5_lobby");
                SessionManager.Instance.StartGame();
                yield return WaitFor(() => PlayerController.Local != null && GameManager.Instance != null, 30f);
                yield return new WaitForSeconds(1.5f);
                var hud = FindAnyObjectByType<ZombieSurvival.UI.HudUI>();
                Check(HasFocus(), "Topshiriq: tanlangan tugma bor");
                float cd = WaveManager.Instance.Countdown.Value;
                yield return Shot("ui5b_briefing");
                Check(WaveManager.Instance.Countdown.Value == cd, "Topshiriq o'qilayotganda taymer turadi");
                hud.DebugBriefing(false); yield return new WaitForSeconds(0.5f);
                Check(WaveManager.Instance.Countdown.Value < cd, "Yopilgach taymer yuradi");
                Check(!ZombieSurvival.Audio.MenuMusic.IsPlaying, "O'yinda menyu musiqasi to'xtadi");
                yield return Shot("ui6_hud");
                PlayerController.Local.GetComponent<PlayerCombat>().DebugSlot(2);
                PlayerController.Local.GetComponent<PlayerHealth>().TakeDamage(75f);
                ItemPickup near = null;
                foreach (var it in ItemPickup.All) if (it.Kind == ItemKind.Battery) { near = it; break; }
                if (near != null) Teleport(near.transform.position + new Vector3(0f, 0.1f, -1.4f), near.transform.position);
                yield return new WaitForSeconds(0.25f);
                yield return Shot("ui7_low");
                hud.DebugMapFull(true); yield return new WaitForSeconds(0.2f);
                yield return Shot("ui8_map"); hud.DebugMapFull(false);
                for (int i = 0; i < 3; i++)
                {
                    hud.DebugPause(i); yield return new WaitForSeconds(0.25f);
                    Check(HasFocus(), "Pauza " + i + ": tanlangan tugma bor");
                    yield return Shot("ui9_pause" + i);
                }
                hud.DebugPause(-1);
                PlayerController.Local.GetComponent<PlayerHealth>().TakeDamage(500f);
                yield return Shot("uiA_down1");
                yield return Shot("uiA_down2");
                yield return new WaitForSeconds(0.6f);
                yield return Shot("uiA_down3");
                yield return WaitFor(() => GameManager.Instance.State.Value == GameState.Defeat, 10f);
                yield return new WaitForSeconds(2f);
                Check(HasFocus(), "Yakun: tanlangan tugma bor");
                yield return Shot("uiB_result");
                // Qayta boshlash, jamoa jadvali va g'alaba ekrani
                SessionManager.Instance.RestartGame();
                yield return WaitFor(() => PlayerController.Local != null && GameManager.Instance != null && GameManager.Instance.State.Value != GameState.Defeat, 30f);
                Check(PlayerController.Local != null && PlayerController.Local.GetComponent<PlayerHealth>().IsUp, "Qayta boshlandi, o'yinchi tirik");
                yield return new WaitForSeconds(1.5f);
                hud = FindAnyObjectByType<ZombieSurvival.UI.HudUI>();
                hud.DebugScores(true); yield return new WaitForSeconds(0.25f);
                yield return Shot("uiC_scores"); hud.DebugScores(false);
                GameManager.Instance.State.Value = GameState.Victory;
                yield return new WaitForSeconds(2.5f);
                Check(HasFocus(), "G'alaba: tanlangan tugma bor");
                yield return Shot("uiD_victory");
                Debug.Log($"[Smoke] RESULT errors={errors}");
                Application.Quit(errors == 0 ? 0 : 2);
            }

            // ------------------------------------------------ Xarita: kichik va katta ko'rinish

            public IEnumerator RunMap()
            {
                yield return WaitFor(() => NetworkManagerController.Instance != null, 10f);
                NetworkManagerController.Instance.StartHost();
                SessionManager.Instance.StartSolo();
                yield return WaitFor(() => PlayerController.Local != null && GameManager.Instance != null, 30f);
                var hud = FindAnyObjectByType<ZombieSurvival.UI.HudUI>();
                Check(hud != null, "HUD bor");
                yield return new WaitForSeconds(2f);
                yield return Shot("map_mini_base");
                hud.DebugMapFull(true); yield return new WaitForSeconds(0.3f);
                yield return Shot("map_full_base");
                hud.DebugMapFull(false);
                Teleport(new Vector3(40f, 0.1f, 2f), new Vector3(60f, 1.5f, 2f));
                yield return new WaitForSeconds(0.5f);
                yield return Shot("map_mini_east");
                hud.DebugMapFull(true); yield return new WaitForSeconds(0.3f);
                yield return Shot("map_full_east");
                Debug.Log($"[Smoke] RESULT errors={errors}");
                Application.Quit(errors == 0 ? 0 : 2);
            }

            // ------------------------------------------------ Lom zarbasi: fazalar surati + haqiqiy zombiga zarar

            public IEnumerator RunMelee()
            {
                yield return WaitFor(() => NetworkManagerController.Instance != null, 10f);
                NetworkManagerController.Instance.StartHost();
                SessionManager.Instance.StartSolo();
                yield return WaitFor(() => PlayerController.Local != null && GameManager.Instance != null, 30f);
                var pc = PlayerController.Local.GetComponent<PlayerCombat>();
                yield return WaitFor(() => ZombieAI.AliveCount > 0, 60f);
                yield return new WaitForSeconds(1f);
                ZombieAI z = null;
                foreach (var c in ZombieAI.All) if (!c.IsDeadNow) { z = c; break; }
                Check(z != null, "Sinov uchun zombi bor");
                pc.DebugSlot(2);
                yield return new WaitForSeconds(0.8f);
                Vector3 zp = z.transform.position;
                Teleport(zp + new Vector3(0f, 0.1f, -1.9f), zp + Vector3.up * 1.3f);
                yield return Shot("m0_idle");
                foreach (var (st, ph) in new[] { ("Chop", 0.30f), ("Chop", 0.37f), ("Chop", 0.40f), ("Chop", 0.44f), ("Slash", 0.20f), ("Slash", 0.36f), ("Slash", 0.45f) })
                {
                    zp = z.transform.position;
                    Teleport(zp + new Vector3(0f, 0.1f, -1.9f), zp + Vector3.up * 1.3f);
                    pc.DebugPose(st, ph);
                    yield return null;
                    yield return Shot($"m_{st}_{Mathf.RoundToInt(ph * 100)}");
                }
                pc.DebugPose("Idle", -1f);
                yield return new WaitForSeconds(0.3f);
                for (int i = 0; i < 2; i++)
                {
                    if (z == null || z.IsDeadNow) break;
                    zp = z.transform.position;
                    Teleport(zp + new Vector3(0f, 0.1f, -1.6f), zp + Vector3.up * 1.3f);
                    float hp = z.Health.Value;
                    pc.DebugSwing();
                    yield return new WaitForSeconds(0.2f);
                    Check(z.Health.Value == hp, "Qo'l ko'tarilayotganda zarar yo'q");
                    yield return new WaitForSeconds(0.4f);
                    Check(z == null || z.IsDeadNow || z.Health.Value < hp, $"{i + 1}-zarba zombiga tegdi ({hp} dan)");
                    yield return new WaitForSeconds(0.6f);
                }
                Debug.Log($"[Smoke] RESULT errors={errors}");
                Application.Quit(errors == 0 ? 0 : 2);
            }

            // ------------------------------------------------ Ikki jarayonli multiplayer sinovi

            public IEnumerator RunHost()
            {
                Debug.Log("[Smoke] HOST start");
                yield return WaitFor(() => NetworkManagerController.Instance != null, 10f);
                Check(NetworkManagerController.Instance.StartHost(), "Host ishga tushdi");
                SessionManager.Instance.GoToLobby();

                yield return WaitFor(() => SessionManager.Instance.Lobby.Count >= 2, 90f);
                Check(SessionManager.Instance.Lobby.Count == 2, "Lobbida 2 o'yinchi bor");
                yield return WaitFor(() => SessionManager.Instance.AllReady(), 30f);
                Check(SessionManager.Instance.AllReady(), "Hamma tayyor");
                SessionManager.Instance.StartGame();

                yield return WaitFor(() => PlayerHealth.All.Count >= 2 && GameManager.Instance != null, 40f);
                Check(PlayerHealth.All.Count == 2, $"O'yinda 2 o'yinchi (haqiqiy {PlayerHealth.All.Count})");
                // Yiqilish va tiriltirish: klient yiqiladi, host uni oyoqqa turg'izadi (zombilar chiqmasdan oldin)
                PlayerHealth mate = null;
                foreach (var p in PlayerHealth.All) if (!p.IsOwner) mate = p;
                var me = PlayerController.Local;
                yield return new WaitForSeconds(4f);
                me.GetComponent<PlayerCombat>().DebugSlot(2);
                Vector3 start = me.transform.position;
                for (float m = 0f; m < 2f; m += Time.deltaTime) { Teleport(start + Vector3.left * m * 3.5f, start + Vector3.left * 20f + Vector3.up * 1.6f); yield return null; }
                me.GetComponent<PlayerCombat>().DebugSlot(1);
                mate.TakeDamage(500f);
                yield return new WaitForSeconds(2.5f);
                Check(mate.IsDown.Value && !mate.IsDead.Value, "Klient yiqildi, lekin tiriltirsa bo'ladi");
                Teleport(mate.transform.position + new Vector3(1.1f, 0f, 0.3f), mate.transform.position + Vector3.up * 0.8f);
                yield return new WaitForSeconds(0.5f);
                mate.GetComponent<RevivalSystem>().ServerSetHolder(NetworkManager.Singleton.LocalClientId, true);
                yield return WaitFor(() => mate.IsUp, 7f);
                Check(mate.IsUp, "Host klientni tiriltirdi");

                yield return WaitFor(() => ZombieAI.AliveCount >= 2, 60f);
                Check(ZombieAI.AliveCount >= 2, $"Zombilar paydo bo'ldi ({ZombieAI.AliveCount})");

                // Bitta buyumni olish: server tomonida bir marta hisoblanishi
                int items = ItemPickup.All.Count;
                yield return new WaitForSeconds(12f);
                Check(NetworkManager.Singleton.ConnectedClientsIds.Count == 2, "Klient hali ulangan");
                Debug.Log($"[Smoke] HOST items={items} zombies={ZombieAI.AliveCount}");
                Finish();
            }

            public IEnumerator RunClient()
            {
                Debug.Log("[Smoke] CLIENT start");
                yield return WaitFor(() => NetworkManagerController.Instance != null, 10f);
                string keepIp = GameSettings.LastAddress;
                Check(NetworkManagerController.Instance.StartClient("127.0.0.1"), "Client ulanishni boshladi");

                yield return WaitFor(() => SessionManager.Instance != null && SessionManager.Instance.IsSpawned && SessionManager.Instance.Lobby.Count >= 2, 40f);
                Check(SessionManager.Instance != null && SessionManager.Instance.Lobby.Count == 2, "Klient lobbi ro'yxatini ko'rdi");
                if (!Application.isBatchMode) { yield return new WaitForSeconds(1f); yield return Shot("net_lobby"); } // grafikali ishga tushsa: ikkinchi o'yinchi ko'rinishi
                SessionManager.Instance.SetReadyRpc(true);

                yield return WaitFor(() => PlayerController.Local != null && GameManager.Instance != null, 60f);
                Check(PlayerController.Local != null, "Klientda mahalliy o'yinchi paydo bo'ldi");
                yield return WaitFor(() => PlayerHealth.All.Count >= 2, 20f);
                Check(PlayerHealth.All.Count == 2, $"Klient ikkala o'yinchini ko'radi ({PlayerHealth.All.Count})");
                Check(!NetworkManager.Singleton.IsServer, "Bu jarayon klient");
                PlayerHealth other = null, mine = PlayerController.Local.GetComponent<PlayerHealth>();
                foreach (var p in PlayerHealth.All) if (p != mine) other = p;
                Vector3 op = other.transform.position;
                yield return new WaitForSeconds(0.5f);
                Teleport(op + new Vector3(0.9f, 0f, 2.6f), op + Vector3.up * 1.1f);
                if (!Application.isBatchMode)
                {
                    yield return new WaitForSeconds(0.5f);
                    yield return Shot("net_mate");
                    yield return WaitFor(() => (other.transform.position - op).magnitude > 1.5f, 10f);
                    Teleport(PlayerController.Local.transform.position, other.transform.position + Vector3.up);
                    yield return Shot("net_mate_run");
                }
                yield return WaitFor(() => mine.IsDown.Value, 15f);
                Check(mine.IsDown.Value, "Klient yiqilganini ko'rdi");
                if (!Application.isBatchMode)
                {
                    yield return new WaitForSeconds(1.5f);
                    yield return Shot("net_down");
                    yield return WaitFor(() => mine.GetComponent<RevivalSystem>().Progress.Value > 0.25f, 8f);
                    yield return Shot("net_revive");
                }
                yield return WaitFor(() => mine.IsUp, 10f);
                Check(mine.IsUp, "Klient oyoqqa turdi");
                yield return WaitFor(() => ZombieAI.All.Count >= 2, 70f);
                Check(ZombieAI.All.Count >= 2, $"Klient zombilarni ko'radi ({ZombieAI.All.Count})");

                if (!Application.isBatchMode) yield return Shot("net_hud");
                // Zombi joylashuvi klientga sinxronlanayotganini tekshiramiz.
                Vector3 p0 = ZombieAI.All.Count > 0 ? ZombieAI.All[0].transform.position : Vector3.zero;
                yield return new WaitForSeconds(4f);
                Vector3 p1 = ZombieAI.All.Count > 0 ? ZombieAI.All[0].transform.position : Vector3.zero;
                Check((p1 - p0).magnitude > 0.5f, $"Zombi klientda harakatlanyapti ({(p1 - p0).magnitude:0.0} m)");
                Check(ItemPickup.All.Count > 0, $"Klient buyumlarni ko'radi ({ItemPickup.All.Count})");
                // Host o'z tekshiruvini tugatguncha ulanib turamiz (host 12 soniyadan keyin ulanishni tekshiradi)
                yield return WaitFor(() => NetworkManager.Singleton == null || !NetworkManager.Singleton.IsConnectedClient, 25f);
                GameSettings.LastAddress = keepIp; // sinov foydalanuvchi sozlamasini o'zgartirmasin
                Finish();
            }

            IEnumerator WaitFor(System.Func<bool> cond, float timeout)
            {
                float t = 0f;
                while (!cond() && t < timeout) { t += Time.unscaledDeltaTime; yield return null; }
            }

            void Finish()
            {
                Debug.Log($"[Smoke] RESULT errors={errors}");
                Debug.Log(errors == 0 ? "[Smoke] DONE OK" : "[Smoke] DONE WITH ERRORS");
                Application.Quit(errors == 0 ? 0 : 2);
            }

            void Check(bool ok, string what)
            {
                if (!ok) errors++; // muvaffaqiyatsiz tekshiruv ham umumiy natijaga kiradi
                Debug.Log($"[Smoke] {(ok ? "PASS" : "FAIL")}: {what}");
            }
        }
#endif
    }
}
