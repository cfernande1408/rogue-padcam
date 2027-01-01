using System.Collections.Generic;
using UnityEngine;

namespace RoguePadCam
{
	/// Evita que el juego disuelva o se salte paredes, solo en tercera persona. Al salir queda todo como estaba.
	public static class Scenery
	{
		private static readonly List<Behaviour> HeldFaders = new List<Behaviour>();
		private static Camera _unculled;

		public static void Enter(object rig)
		{
			Leave();
			if (!Main.Settings.SolidWalls)
			{
				return;
			}
			if (GameApi.WallFader != null)
			{
				foreach (Object found in Object.FindObjectsOfType(GameApi.WallFader))
				{
					Behaviour fader = found as Behaviour;
					if (fader != null && fader.enabled)
					{
						fader.enabled = false;
						HeldFaders.Add(fader);
					}
				}
			}
			Camera camera = GameApi.CameraOf(rig);
			if (camera != null && camera.useOcclusionCulling)
			{
				// El juego puede descartar paredes calculando solo para la vista desde arriba.
				camera.useOcclusionCulling = false;
				_unculled = camera;
			}
		}

		/// Si el juego vuelve a encender la transparencia a mitad, se apaga otra vez.
		public static void Hold()
		{
			foreach (Behaviour fader in HeldFaders)
			{
				if (fader != null && fader.enabled)
				{
					fader.enabled = false;
				}
			}
		}

		public static void Leave()
		{
			if (_unculled != null)
			{
				_unculled.useOcclusionCulling = true;
			}
			_unculled = null;
			foreach (Behaviour fader in HeldFaders)
			{
				if (fader != null)
				{
					fader.enabled = true;
				}
			}
			HeldFaders.Clear();
		}
	}
}
