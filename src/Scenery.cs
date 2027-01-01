using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RoguePadCam
{
	/// Escenario visto desde abajo: paredes que el juego disuelve y techos que esconde.
	/// Todo se cambia solo en tercera persona y se deja como estaba al salir.
	public static class Scenery
	{
		public const int CeilingsOff = 0;
		public const int CeilingsShadow = 1; // mallas que solo proyectan sombra
		public const int CeilingsAll = 2;    // además, las que tienen el dibujado apagado

		private const float AboveHead = 2.5f;
		private const float MinSize = 2f;
		private const float RescanTime = 120f;

		private static readonly List<Renderer> Candidates = new List<Renderer>();
		private static readonly List<Renderer> ShownShadow = new List<Renderer>();
		private static readonly List<Renderer> ShownDisabled = new List<Renderer>();
		private static readonly List<Behaviour> HeldFaders = new List<Behaviour>();
		private static Camera _unculled;
		private static object _scannedRig;
		private static float _scanTime;

		public static string LastReport = "-";

		public static void Enter(object rig, Vector3 character)
		{
			Leave();
			if (Main.Settings.SolidWalls && GameApi.WallFader != null)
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
			if (Main.Settings.SolidWalls && camera != null && camera.useOcclusionCulling)
			{
				// El juego puede descartar paredes calculando solo para la vista desde arriba.
				camera.useOcclusionCulling = false;
				_unculled = camera;
			}
			int mode = Main.Settings.Ceilings;
			if (mode == CeilingsOff)
			{
				return;
			}
			ScanIfNeeded(rig);
			foreach (Renderer renderer in Candidates)
			{
				if (renderer == null || !IsAbove(renderer.bounds, character))
				{
					continue;
				}
				if (renderer.enabled && renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
				{
					renderer.shadowCastingMode = ShadowCastingMode.On;
					ShownShadow.Add(renderer);
				}
				else if (mode == CeilingsAll && !renderer.enabled)
				{
					renderer.enabled = true;
					ShownDisabled.Add(renderer);
				}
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
			foreach (Renderer renderer in ShownShadow)
			{
				if (renderer != null)
				{
					renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
				}
			}
			foreach (Renderer renderer in ShownDisabled)
			{
				if (renderer != null)
				{
					renderer.enabled = false;
				}
			}
			HeldFaders.Clear();
			ShownShadow.Clear();
			ShownDisabled.Clear();
		}

		private static bool IsAbove(Bounds bounds, Vector3 character)
		{
			return bounds.min.y > character.y + AboveHead && Mathf.Max(bounds.size.x, bounds.size.z) > MinSize;
		}

		// Recorrer la zona entera cuesta: se hace una vez y se reutiliza al volver de diálogos y combates.
		private static void ScanIfNeeded(object rig)
		{
			bool stale = !ReferenceEquals(rig, _scannedRig) || Time.realtimeSinceStartup - _scanTime > RescanTime;
			for (int i = 0; i < Candidates.Count && !stale; i++)
			{
				stale = Candidates[i] == null;
			}
			if (!stale)
			{
				return;
			}
			_scannedRig = rig;
			_scanTime = Time.realtimeSinceStartup;
			Candidates.Clear();
			foreach (MeshRenderer renderer in Object.FindObjectsOfType<MeshRenderer>())
			{
				if (!renderer.enabled || renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
				{
					Candidates.Add(renderer);
				}
			}
		}

		/// Dice qué hay justo encima del personaje, tal y como lo deja el juego, y lo detalla en el log.
		public static void Report(object rig)
		{
			Transform character = GameApi.Character;
			Camera camera = GameApi.CameraOf(rig);
			if (character == null || camera == null)
			{
				return;
			}
			Vector3 position = character.position;
			bool active = ThirdPersonCamera.IsActive;
			Leave();
			int visible = 0, shadow = 0, disabled = 0, inactive = 0, layer = 0;
			StringBuilder names = new StringBuilder();
			foreach (MeshRenderer renderer in Object.FindObjectsOfType<MeshRenderer>(true))
			{
				Bounds bounds = renderer.bounds;
				if (!IsAbove(bounds, position)
					|| position.x < bounds.min.x - 3f || position.x > bounds.max.x + 3f
					|| position.z < bounds.min.z - 3f || position.z > bounds.max.z + 3f)
				{
					continue;
				}
				string kind;
				if (!renderer.gameObject.activeInHierarchy) { inactive++; kind = "inactive"; }
				else if (!renderer.enabled) { disabled++; kind = "disabled"; }
				else if (renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly) { shadow++; kind = "shadow only"; }
				else if ((camera.cullingMask & (1 << renderer.gameObject.layer)) == 0) { layer++; kind = "hidden layer"; }
				else { visible++; kind = "visible"; }
				if (names.Length < 6000)
				{
					names.Append("\n  ").Append(kind).Append(": ").Append(renderer.name)
						.Append(" at ").Append((bounds.min.y - position.y).ToString("0.0")).Append(" m");
				}
			}
			LastReport = "V" + visible + " S" + shadow + " A" + disabled + " I" + inactive + " C" + layer;
			Main.WriteInfo("Ceilings above the character: " + LastReport + "  far=" + camera.farClipPlane.ToString("0") + names);
			if (active)
			{
				Enter(rig, position);
			}
		}
	}
}
