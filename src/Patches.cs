using System;
using UnityEngine;

namespace RoguePadCam
{
	/// Puntos donde el mod se engancha al juego (los aplica Main.ApplyPatches).
	public static class Patches
	{
		public static bool StickHooked;

		private static Vector2 _stick;
		private static int _stickFrame = -10;

		/// Stick derecho en bruto. El juego solo avisa mientras está inclinado.
		public static Vector2 Stick
		{
			get
			{
				if (!StickHooked)
				{
					return new Vector2(GameApi.RewiredAxis("RightStickX"), GameApi.RewiredAxis("RightStickY"));
				}
				return Time.frameCount - _stickFrame > 1 ? new Vector2(0f, 0f) : _stick;
			}
		}

		// Mientras el stick es nuestro, el juego recibe cero: ni gira ni hace zoom a la vez.
		public static void StickPrefix(ref Vector2 __1)
		{
			_stick = __1;
			_stickFrame = Time.frameCount;
			if (ThirdPersonCamera.OwnsStick)
			{
				__1 = new Vector2(0f, 0f);
			}
		}

		// El R3 del juego (girar/desplazar cámara) se aparta mientras ese clic es del mod. En combate sigue igual.
		public static bool RotateTogglePrefix()
		{
			return !ThirdPersonCamera.OwnsClick;
		}

		public static void PartyBarPrefix(object __instance, ref bool __0)
		{
			PartyBar.OnGameHides(__instance, ref __0);
		}

		public static void RigPrefix(object __instance)
		{
			try
			{
				ThirdPersonCamera.BeforeRig(__instance);
			}
			catch (Exception ex)
			{
				Main.WriteLog("RigPrefix", ex);
			}
		}

		public static void RigPostfix(object __instance)
		{
			try
			{
				ThirdPersonCamera.AfterRig(__instance);
			}
			catch (Exception ex)
			{
				Main.WriteLog("RigPostfix", ex);
			}
		}

		public static void ZoomPostfix()
		{
			try
			{
				ThirdPersonCamera.HoldLens();
			}
			catch (Exception ex)
			{
				Main.WriteLog("ZoomPostfix", ex);
			}
		}

		public static void BasisPostfix(object __instance)
		{
			try
			{
				ThirdPersonCamera.FixScreenBasis(__instance);
			}
			catch (Exception ex)
			{
				Main.WriteLog("BasisPostfix", ex);
			}
		}

		// Carteles y marcadores: el juego usa una matriz guardada que no conoce nuestra posición.
		public static void ViewportPostfix(object __instance, Vector3 __0, ref Vector2 __result)
		{
			if (!ThirdPersonCamera.IsActive)
			{
				return;
			}
			Camera camera = GameApi.CameraOf(__instance);
			if (camera != null)
			{
				Vector3 point = camera.WorldToViewportPoint(__0);
				__result = point.z > 0f ? new Vector2(point.x, point.y) : new Vector2(-1f, -1f);
			}
		}
	}
}
