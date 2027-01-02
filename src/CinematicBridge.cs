using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RoguePadCam
{
	/// Convivencia con Cinematic Camera, de nublet088 (Nexus 981), con permiso de su autor.
	/// Por defecto la suya lleva diálogos y escenas; se puede ampliar a la isométrica y el combate. La tercera persona es siempre nuestra.
	/// No se toca su archivo: solo se le dice en memoria cuándo no puede usar la cámara.
	public static class CinematicBridge
	{
		private const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

		// Valores de Settings.CinematicUse.
		public const int DialoguesAndScenes = 0;
		public const int OnlyDialogues = 1;
		public const int Everywhere = 2;
		public const int Nowhere = 3;

		// Valores de Settings.SceneView.
		public const int SceneClose = 0;
		public const int SceneShoulder = 1;
		public const int SceneIsometric = 2;

		private static MethodInfo _release;
		private static bool _tried;
		private static FieldInfo _shotTilt, _shotStart;
		private static float _lastShot;
		private static int _tiltFrame = -100;
		private static bool _unsaved;

		public static bool Attached { get; private set; }

		/// Se puede inclinar su cámara en los diálogos con el mando.
		public static bool CanTilt { get; private set; }

		public static string Status
		{
			get
			{
				if (!Attached)
				{
					return Texts.T("Not found", "No detectada");
				}
				switch (Main.Settings.CinematicUse)
				{
					case Everywhere: return Texts.T("Everywhere but third person", "Todo menos 3ª persona");
					case Nowhere: return "No";
					default: return Texts.T("Dialogues and scenes", "Diálogos y escenas");
				}
			}
		}

		/// Si le toca a su cámara ahora mismo. Si no, manda la del juego.
		public static bool HasTurn
		{
			get
			{
				if (!Attached)
				{
					return false;
				}
				if (GameApi.InCutscene && Main.Settings.SceneView == SceneIsometric)
				{
					return false;
				}
				switch (Main.Settings.CinematicUse)
				{
					case Everywhere: return true;
					case Nowhere: return false;
					default: return GameApi.InScene;
				}
			}
		}

		/// "Solo diálogos" (0.5.9) es ahora la vista isométrica en escenas.
		public static int NextUse(int use, int step)
		{
			int[] order = { DialoguesAndScenes, Everywhere, Nowhere };
			return order[(Mathf.Max(0, Array.IndexOf(order, use)) + step + 3) % 3];
		}

		private static bool HasClose
		{
			get { return Attached && Main.Settings.CinematicUse != Nowhere; }
		}

		public static string SceneStatus
		{
			get
			{
				switch (Main.Settings.SceneView)
				{
					case SceneShoulder: return Texts.T("Over the shoulder", "Al hombro");
					case SceneClose: if (HasClose) return Texts.T("Cinematic (close)", "Cinematográfica (cerca)"); break;
				}
				return Texts.T("Isometric", "Isométrica");
			}
		}

		/// Cerca -> al hombro -> isométrica. Sin Cinematic Camera no hay vista de cerca.
		public static void NextSceneView(int step)
		{
			int now = Main.Settings.SceneView == SceneClose && !HasClose ? SceneIsometric : Main.Settings.SceneView;
			do
			{
				now = (now + step + 3) % 3;
			}
			while (now == SceneClose && !HasClose);
			Main.Settings.SceneView = now;
		}

		/// Se llama con una partida en marcha, cuando ya están cargados todos los mods.
		public static void TryAttach(Harmony harmony)
		{
			if (_tried || harmony == null)
			{
				return;
			}
			_tried = true;
			Type director = Find("CinematicCamera.Director");
			if (director == null)
			{
				return;
			}
			PropertyInfo usable = director.GetProperty("Usable", Any);
			Type pad = director.Assembly.GetType("CinematicCamera.Pad", false);
			MethodInfo heldStill = pad == null ? null : pad.GetMethod("HeldStill", Any, null, Type.EmptyTypes, null);
			_release = director.GetMethod("Release", Any, null, Type.EmptyTypes, null);
			if (usable == null || _release == null || heldStill == null || heldStill.ReturnType != typeof(bool))
			{
				Main.WriteLog("Cinematic Camera found, but this version is not supported", null);
				return;
			}
			harmony.Patch(usable.GetGetMethod(true), null, new HarmonyMethod(typeof(CinematicBridge).GetMethod("UsablePostfix")));
			harmony.Patch(heldStill, null, new HarmonyMethod(typeof(CinematicBridge).GetMethod("HeldStillPostfix")));
			Attached = true;
			AttachTilt(harmony, director);
		}

		// En los diálogos su mando solo gira y hace zoom. La inclinación ya la tiene, pero para el ratón.
		private static void AttachTilt(Harmony harmony, Type director)
		{
			Type stick = director.Assembly.GetType("CinematicCamera.Stick", false);
			MethodInfo read = stick == null ? null : stick.GetMethod("Read", Any, null,
				new[] { typeof(float), typeof(float), typeof(bool), typeof(bool) }, null);
			MethodInfo talk = director.GetMethod("Talk", Any, null, new[] { typeof(float) }, null);
			_shotTilt = director.GetField("shotTilt", Any);
			_shotStart = director.GetField("shotStart", Any);
			if (read == null || talk == null || _shotTilt == null || _shotStart == null)
			{
				Main.WriteLog("Cinematic Camera: tilt in dialogues is not available in this version", null);
				return;
			}
			harmony.Patch(read, new HarmonyMethod(typeof(CinematicBridge).GetMethod("StickReadPrefix")));
			harmony.Patch(talk, new HarmonyMethod(typeof(CinematicBridge).GetMethod("TalkPrefix")));
			_lastShot = -1f;
			CanTilt = true;
		}

		// __2 = R3 pulsado, __3 = en un diálogo. Leído como si no lo fuera, arriba y abajo inclinan en vez de hacer zoom.
		public static void StickReadPrefix(bool __2, ref bool __3)
		{
			if (__2 && __3 && Main.Settings.DialogueTilts)
			{
				__3 = false;
				_tiltFrame = Time.frameCount;
			}
		}

		// Cada vez que cambia quien habla, su cámara olvida la inclinación: aquí se recuerda.
		public static void TalkPrefix()
		{
			float shot = (float)_shotStart.GetValue(null);
			if (shot != _lastShot)
			{
				_lastShot = shot;
				_shotTilt.SetValue(null, Main.Settings.DialogueAngle);
			}
			else if (Time.frameCount - _tiltFrame <= 2)
			{
				Main.Settings.DialogueAngle = (float)_shotTilt.GetValue(null);
				_unsaved = true;
			}
		}

		/// Guarda el ángulo al soltar el stick, no en cada fotograma.
		public static void Tick()
		{
			if (_unsaved && Time.frameCount - _tiltFrame > 30)
			{
				_unsaved = false;
				Main.SaveSettings();
			}
		}

		public static void Reset()
		{
			Attached = false;
			CanTilt = false;
			_tried = false;
			_release = null;
		}

		/// Le hace soltar la cámara antes de medirla y colocar la nuestra.
		public static void TakeOver()
		{
			if (Attached)
			{
				_release.Invoke(null, null);
			}
		}

		public static void UsablePostfix(ref bool __result)
		{
			if (__result && (ThirdPersonCamera.IsActive || !HasTurn))
			{
				__result = false;
			}
		}

		// Mantener el stick pulsado abre nuestro menú; sin esto abriría a la vez su vista de retrato.
		public static void HeldStillPostfix(ref bool __result)
		{
			if (ThirdPersonCamera.OwnsClick)
			{
				__result = false;
			}
		}

		private static Type Find(string name)
		{
			foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				Type type = assembly.GetType(name, false);
				if (type != null)
				{
					return type;
				}
			}
			return null;
		}
	}
}
