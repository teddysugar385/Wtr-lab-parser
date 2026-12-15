using System;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Exuvia;

// [iOS] The iOS BepInEx loader runs Awake/Start on plugins but never dispatches
// Update/LateUpdate/OnGUI to the plugin component, which on device silently
// killed every per-frame system of the mod: the Skins menu buttons, the
// own-mode texture scan, skins-folder hot reload and all background work queues.
// Heart is a plain MonoBehaviour on its own runtime GameObject - the engine
// dispatches it like any game object - and becomes the mod's heartbeat.
// Backups, in order: a SynchronizationContext pump (dispatch-free, main
// thread), a postfix on the hookable UIManager.SetState (menu transitions),
// and the plugin's own lifecycle methods when no heartbeat exists (desktop).
internal sealed class Heart : MonoBehaviour
{
        internal static Heart I;

        private Plugin owner;

        private static int lastUpdateFrame = -1;

        private static int lastLateFrame = -1;

        private static SynchronizationContext ctx;

        private static bool ctxRunning;

        private static int pumpErrors;

        internal static void Start(Plugin plugin)
        {
                if (I != null)
                {
                        return;
                }
                try
                {
                        GameObject gameObject = new GameObject("Exuvia Heartbeat");
                        DontDestroyOnLoad(gameObject);
                        Heart heart = gameObject.AddComponent<Heart>();
                        heart.owner = plugin;
                        try
                        {
                                // keep scene events alive even if the loader ever destroys
                                // the plugin object (its OnDestroy unsubscribes)
                                SceneManager.sceneLoaded += heart.OnScene;
                                SceneManager.sceneLoaded -= plugin.OnSceneLoaded;
                        }
                        catch (Exception)
                        {
                        }
                        Plugin.Log.LogInfo("Exuvia [mobile]: heartbeat started (the iOS loader does not call Update/OnGUI on plugins, so the mod drives itself now).");
                }
                catch (Exception ex)
                {
                        Plugin.Log.LogWarning("Exuvia [mobile]: heartbeat object failed (" + ex.Message + ") - plugin messages stay the driver.");
                }
                try
                {
                        ctx = SynchronizationContext.Current;
                        if (ctx != null)
                        {
                                ctxRunning = true;
                                ctx.Post(PumpFromContext, null);
                                Plugin.Log.LogInfo("Exuvia [mobile]: SynchronizationContext pump armed as backup driver.");
                        }
                }
                catch (Exception)
                {
                        ctxRunning = false;
                }
                try
                {
                        // UIManager.SetState is a game (Assembly-CSharp) method: hook points
                        // exist for it on iPhone, so it fires on every menu transition and
                        // pumps the mod even if both component dispatch and the context die.
                        MethodInfo method = typeof(UIManager).GetMethod("SetState", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        MethodInfo methodInfo = typeof(Heart).GetMethod("StatePump", BindingFlags.Static | BindingFlags.NonPublic);
                        if (method != null && methodInfo != null)
                        {
                                new Harmony("sova.exuvia.heart").Patch(method, null, new HarmonyMethod(methodInfo));
                                Plugin.Log.LogInfo("Exuvia [mobile]: menu-state pump armed (UIManager.SetState).");
                        }
                }
                catch (Exception)
                {
                }
        }

        internal static MonoBehaviour Host(MonoBehaviour fallback)
        {
                Heart heart = I;
                if (heart != null)
                {
                        return heart;
                }
                return fallback;
        }

        internal static bool Running
        {
                get
                {
                        return I != null;
                }
        }

        private void Awake()
        {
                I = this;
        }

        private void OnDestroy()
        {
                if (I == this)
                {
                        I = null;
                }
                ctxRunning = false;
        }

        private void OnApplicationQuit()
        {
                ctxRunning = false;
        }

        private void OnScene(Scene scene, LoadSceneMode mode)
        {
                Plugin plugin = owner;
                if (!ReferenceEquals(plugin, null))
                {
                        plugin.OnSceneLoaded(scene, mode);
                }
        }

        private void Update()
        {
                PumpUpdate();
        }

        private void LateUpdate()
        {
                PumpLate();
        }

        private void OnGUI()
        {
                PumpGui();
        }

        internal static void PumpUpdate()
        {
                try
                {
                        Heart heart = I;
                        if (heart == null || ReferenceEquals(heart.owner, null))
                        {
                                return;
                        }
                        int frameCount = Time.frameCount;
                        if (lastUpdateFrame == frameCount)
                        {
                                return;
                        }
                        lastUpdateFrame = frameCount;
                        heart.owner.UpdateBody();
                }
                catch (Exception ex)
                {
                        // [iOS r4] r3 logged a bare message here every frame; include the
                        // exception type so the failing subsystem is identifiable at a glance
                        if (pumpErrors < 3 || pumpErrors % 900 == 0)
                        {
                                string stack = ex.StackTrace;
                                Plugin.Log.LogWarning("Exuvia [mobile]: heartbeat update error: " + ex.GetType().Name + ": " + ex.Message + ((stack != null && stack.Length > 0) ? (" @ " + FirstLine(stack)) : ""));
                        }
                        pumpErrors++;
                }
        }

        private static string FirstLine(string text)
        {
                int num = text.IndexOf('\n');
                if (num > 0)
                {
                        text = text.Substring(0, num);
                }
                return text.Trim();
        }

        internal static void PumpLate()
        {
                try
                {
                        Heart heart = I;
                        if (heart == null || ReferenceEquals(heart.owner, null))
                        {
                                return;
                        }
                        int frameCount = Time.frameCount;
                        if (lastLateFrame == frameCount)
                        {
                                return;
                        }
                        lastLateFrame = frameCount;
                        heart.owner.LateUpdateBody();
                }
                catch (Exception)
                {
                }
        }

        internal static void PumpGui()
        {
                try
                {
                        Heart heart = I;
                        if (heart == null || ReferenceEquals(heart.owner, null))
                        {
                                return;
                        }
                        heart.owner.OnGuiBody();
                }
                catch (Exception)
                {
                }
        }

        private static void StatePump()
        {
                PumpUpdate();
        }

        private static void PumpFromContext(object state)
        {
                if (!ctxRunning)
                {
                        return;
                }
                try
                {
                        // Unity pumps its SynchronizationContext on the main thread every
                        // frame; if component dispatch ever stops working, this backup
                        // keeps the whole mod alive. Frame guards prevent double work.
                        PumpUpdate();
                        PumpLate();
                }
                catch (Exception)
                {
                }
                try
                {
                        if (ctxRunning && ctx != null)
                        {
                                ctx.Post(PumpFromContext, null);
                        }
                }
                catch (Exception)
                {
                        ctxRunning = false;
                }
        }
}
