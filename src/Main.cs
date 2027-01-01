using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityModManagerNet;
using Object = UnityEngine.Object;

namespace RoguePadCam
{
	public static class Main
	{
		private const int MaxRepeats = 3;

		private static readonly object LogLock = new object();
		private static readonly Dictionary<string, int> LogCounts = new Dictionary<string, int>();
		private static readonly List<string> Errors = new List<string>();
		private static string _logFilePath;
		private static Harmony _harmony;
		private static GameObject _driverObject;
		private static UnityModManager.ModEntry _modEntry;

		public static Harmony Harmony
		{
			get { return _harmony; }
		}

		public static Settings Settings { get; private set; } = new Settings();

		/// Cada paso va protegido por separado: si uno falla, el resto del mod sigue funcionando
		/// y el error se ve en las opciones del mod.
		public static bool Load(UnityModManager.ModEntry modEntry)
		{
			_modEntry = modEntry;
			_logFilePath = Path.Combine(modEntry.Path, "RoguePadCam.log");
			modEntry.OnGUI = OnGUI;
			Unload(modEntry);
			Step("settings", () => Settings = UnityModManager.ModSettings.Load<Settings>(modEntry) ?? new Settings());
			Step("limits", () => { Settings.Migrate(); Settings.ClampAll(); });
			Step("object", () =>
			{
				_driverObject = new GameObject("RoguePadCam");
				Object.DontDestroyOnLoad(_driverObject);
			});
			Step("menu", () => PadMenu.Instance = _driverObject.AddComponent<PadMenu>());
			Step("camera", () => _driverObject.AddComponent<ThirdPersonCamera>());
			Step("patches", () => ApplyPatches(modEntry.Info.Id));
			// Siempre true: el gestor solo enseña las opciones (y los errores) de los mods activos.
			return true;
		}

		private static bool Step(string name, Action action)
		{
			try
			{
				action();
				return true;
			}
			catch (Exception ex)
			{
				WriteLog("Failed to load: " + name, ex);
				return false;
			}
		}

		private static void ApplyPatches(string id)
		{
			_harmony = new Harmony(id);
			GameApi.Init();
			Patch(GameApi.RigUpdate, "RigPrefix", "RigPostfix");
			Patch(GameApi.RigScreenBasis, null, "BasisPostfix");
			Patch(GameApi.RigWorldToViewport, null, "ViewportPostfix");
			Patch(GameApi.TickZoom, null, "ZoomPostfix");
			Patch(GameApi.RotateToggle, "RotateTogglePrefix", null);
			Patches.StickHooked = Patch(GameApi.RightStick, "StickPrefix", null);
			foreach (string name in GameApi.Missing)
			{
				WriteLog("Not found in the game: " + name, null);
			}
		}

		private static bool Patch(MethodBase target, string prefix, string postfix)
		{
			if (target == null)
			{
				return false; // ya consta en GameApi.Missing
			}
			return Step("patch " + target.Name, () => _harmony.Patch(target, Hook(prefix), Hook(postfix)));
		}

		private static HarmonyMethod Hook(string name)
		{
			return name == null ? null : new HarmonyMethod(typeof(Patches).GetMethod(name));
		}

		public static void Unload(UnityModManager.ModEntry modEntry)
		{
			try
			{
				if (_harmony != null)
				{
					_harmony.UnpatchAll(modEntry.Info.Id);
				}
				_harmony = null;
				if (_driverObject != null)
				{
					ThirdPersonCamera.Shutdown();
					CinematicBridge.Reset();
					Object.Destroy(_driverObject);
					_driverObject = null;
				}
			}
			catch (Exception ex)
			{
				WriteLog("Unload failed", ex);
			}
		}

		public static void ResetSettings()
		{
			Settings = new Settings { HintShown = true, Version = 4 };
		}

		public static void SaveSettings()
		{
			if (_modEntry == null)
			{
				return;
			}
			try
			{
				Settings.ClampAll();
				UnityModManager.ModSettings.Save(Settings, _modEntry);
			}
			catch (Exception ex)
			{
				WriteLog("SaveSettings", ex);
			}
		}

		private static void OnGUI(UnityModManager.ModEntry modEntry)
		{
			string button = PadMenu.ButtonName(Settings.ToggleButton);
			GUILayout.Label("Rogue PadCam 0.5.1: " + Texts.T(
				"hold " + button + " while playing to change the settings.",
				"mantén " + button + " mientras juegas para cambiar los ajustes."), Array.Empty<GUILayoutOption>());
			foreach (string error in Errors)
			{
				GUILayout.Label(error, Array.Empty<GUILayoutOption>());
			}
		}

		public static void WriteInfo(string text)
		{
			if (_logFilePath != null)
			{
				File.AppendAllText(_logFilePath, text + "\n");
			}
		}

		/// Escribe como mucho MaxRepeats veces el mismo error, para no llenar el disco desde Update.
		public static void WriteLog(string message, Exception ex)
		{
			if (_logFilePath == null)
			{
				return;
			}
			lock (LogLock)
			{
				string key = message + "|" + (ex == null ? "" : ex.GetType().Name + ex.Message);
				int count;
				LogCounts.TryGetValue(key, out count);
				if (count >= MaxRepeats || LogCounts.Count > 200)
				{
					return;
				}
				LogCounts[key] = count + 1;
				if (count == 0 && Errors.Count < 12)
				{
					Exception root = ex;
					while (root != null && root.InnerException != null)
					{
						root = root.InnerException;
					}
					Errors.Add("ERROR " + message + ": " + (root == null ? "" : root.GetType().Name + ": " + root.Message));
				}
				try
				{
					File.AppendAllText(_logFilePath, message + "\n " + ex + "\n");
				}
				catch (Exception)
				{
				}
			}
		}
	}
}
