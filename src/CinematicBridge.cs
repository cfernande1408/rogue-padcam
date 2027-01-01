using System;
using System.Reflection;
using HarmonyLib;

namespace RoguePadCam
{
	/// Convivencia con Cinematic Camera, de nublet088 (Nexus 981), con permiso de su autor.
	/// Por defecto la suya lleva diálogos y escenas; se puede ampliar a la isométrica y el combate. La tercera persona es siempre nuestra.
	/// No se toca su archivo: solo se le dice en memoria cuándo no puede usar la cámara.
	public static class CinematicBridge
	{
		private const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

		private static MethodInfo _release;
		private static bool _tried;

		public static bool Attached { get; private set; }

		public static string Status
		{
			get { return !Attached ? Texts.T("Not found", "No detectada")
					: Main.Settings.CinematicEverywhere ? Texts.T("Everywhere but third person", "Todo menos 3ª persona")
					: Texts.T("Dialogues and scenes", "Diálogos y escenas"); }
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
		}

		public static void Reset()
		{
			Attached = false;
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
			if (__result && (ThirdPersonCamera.IsActive || (!Main.Settings.CinematicEverywhere && ThirdPersonCamera.InPlay)))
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
