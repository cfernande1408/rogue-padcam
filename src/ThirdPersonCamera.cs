using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoguePadCam
{
	/// Cámara en tercera persona. Cada frame:
	///  1. antes de que el juego mueva su cámara, se le devuelve la suya (BeforeRig);
	///  2. después, se coloca la nuestra solo para dibujar (AfterRig).
	/// Así el juego nunca ve cambios raros y su zoom queda intacto al volver.
	public enum View { Isometric, ThirdPerson, Shoulder }

	public class ThirdPersonCamera : MonoBehaviour
	{
		private const float NearClip = 0.1f;
		private const float MinPitch = -45f;
		private const float MinOrbit = -5f; // a partir de aquí la cámara no baja más: solo mira hacia arriba
		private const float MaxPitch = 60f;
		private const float CameraRadius = 0.25f;
		private const float MinCollisionDistance = 0.6f;
		private const float PullInRate = 12f;
		private const float PullOutRate = 3f;
		private const float RecenterSpeed = 540f;
		private const float ZoomSpeed = 5f;
		private const float ReturnDelay = 0.4f;
		// Palancas y mecanismos van por tramos: escena, un momento normal, otra escena. Hay que esperar a que acabe todo.
		private const float SceneReturnDelay = 1.5f;
		private const float MaxReturnDelay = 6f;
		private const float SettledAfter = 8f;
		private const int RaycastLayers = -5; // todas menos "Ignore Raycast"

		private static readonly ButtonGesture Gesture = new ButtonGesture();
		private static readonly RaycastHit[] Hits = new RaycastHit[64];
		private static readonly Dictionary<int, bool> UnitColliders = new Dictionary<int, bool>();

		private static View _view;      // lo que ha elegido el jugador
		private static float _side;
		private static bool _allowed;   // si ahora mismo se puede
		private static float _calmTime;
		private static float _returnDelay = ReturnDelay;
		private static float _sceneDelay = SceneReturnDelay;
		private static float _activeTime;
		private static bool _inCutscene;
		private static bool _backFromScene;
		private static object _rig;
		private static bool _switchedCursor;

		private static Vector3 _cleanPosition;
		private static Quaternion _cleanRotation;
		private static bool _hasClean;
		private static Vector3 _cameraOffset;      // cámara respecto al rig
		private static Quaternion _cameraRotation;

		private static float _savedFov, _savedNear, _savedFar;
		private static bool _lensSaved;

		private static float _yaw, _pitch, _distance, _lookX, _lookY, _sinceLook;
		private static bool _recenter;
		private static bool _waitCenter;
		private static Vector3 _lastPosition;

		public static bool IsActive { get; private set; }

		/// Exploración o combate: todo lo que no es un diálogo o una escena.
		public static bool InPlay
		{
			get { return !GameApi.InScene; }
		}

		private static float WantedDistance
		{
			get { return _view == View.Shoulder ? Main.Settings.ShoulderDistance : Main.Settings.Distance; }
		}

		private static float WantedSide
		{
			get { return _view == View.Shoulder ? Main.Settings.ShoulderSide : Main.Settings.ShoulderOffset; }
		}

		/// Nombre de la cámara que se está viendo, o null si manda un menú o un mapa.
		public static string CurrentName
		{
			get
			{
				if (IsActive)
				{
					return _view == View.Shoulder ? Texts.T("Over the shoulder", "Al hombro") : Texts.T("Third person", "Tercera persona");
				}
				if (GameApi.InScene)
				{
					return CinematicBridge.Attached ? "Cinematic Camera" : null;
				}
				return _allowed || GameApi.InCombat ? Texts.T("Isometric", "Isométrica") : null;
			}
		}

		public static bool OwnsClick
		{
			get { return IsActive || (_allowed && Main.Settings.ToggleButton == Settings.R3); }
		}

		public static bool OwnsStick
		{
			get { return IsActive || PadMenu.IsOpen; }
		}

		private void Update()
		{
			try
			{
				float dt = Time.unscaledDeltaTime;
				UpdateState(dt);
				HandlePad(dt);
				PartyBar.Tick(dt);
				CinematicBridge.Tick();
			}
			catch (Exception ex)
			{
				Main.WriteLog("Update", ex);
			}
		}

		private static void UpdateState(float dt)
		{
			bool combat = GameApi.InCombat;
			if (combat && !Main.Settings.ReturnAfterCombat)
			{
				_view = View.Isometric;
			}
			else if (_view == View.Shoulder && !Main.Settings.ShoulderView)
			{
				_view = View.ThirdPerson;
			}
			Component rig = _rig as Component;
			_allowed = rig != null && !combat && GameApi.Exploring(_rig) && GameApi.Character != null;
			if (!_allowed)
			{
				if (GameApi.InCutscene)
				{
					if (IsActive && _backFromScene && _activeTime < SettledAfter)
					{
						_sceneDelay = Mathf.Min(_sceneDelay * 2f, MaxReturnDelay); // se volvió demasiado pronto
					}
					_inCutscene = true;
					_returnDelay = _sceneDelay;
				}
				else
				{
					_inCutscene = false;
					_returnDelay = ReturnDelay;
				}
				_calmTime = 0f;
				_activeTime = 0f;
				Deactivate();
				return;
			}
			if (OwnsClick)
			{
				GameApi.UseRotateMode(); // sin el R3 del juego no habría forma de salir del modo desplazar
			}
			_calmTime += dt;
			if (IsActive)
			{
				_activeTime += dt;
				if (_activeTime >= SettledAfter)
				{
					_backFromScene = false;
					_sceneDelay = SceneReturnDelay;
				}
			}
			else if (_view != View.Isometric && _calmTime >= _returnDelay && !GameApi.CameraTravelling(_rig))
			{
				Activate();
				_activeTime = 0f;
				_backFromScene = _inCutscene;
				_inCutscene = false;
			}
		}

		private static void HandlePad(float dt)
		{
			PadMenu menu = PadMenu.Instance;
			if (PadMenu.IsOpen && !_allowed)
			{
				menu.Close();
			}
			if (menu != null)
			{
				menu.KeepLabel();
			}
			Vector2 stick = Patches.Stick;
			bool pressed = Input.GetKey((KeyCode)Main.Settings.ToggleButton);
			bool wasZooming = Gesture.Zooming;
			PadAction action = Gesture.Update(pressed, _allowed, IsActive && !PadMenu.IsOpen, stick.x, stick.y, dt);
			if (PadMenu.IsOpen)
			{
				if (action == PadAction.Tap)
				{
					menu.Close();
				}
				else
				{
					menu.Navigate(stick.x, stick.y, dt);
				}
				return;
			}
			switch (action)
			{
				case PadAction.Tap:
					Toggle();
					break;
				case PadAction.Hold:
					if (menu != null)
					{
						menu.Open();
					}
					return;
				case PadAction.Recenter:
					_recenter = true;
					break;
			}
			if (Gesture.Zooming)
			{
				if (_view == View.Shoulder)
				{
					Main.Settings.ShoulderDistance = Mathf.Clamp(Main.Settings.ShoulderDistance - stick.y * 2f * dt, 1f, 3.5f);
				}
				else
				{
					Main.Settings.Distance = Mathf.Clamp(Main.Settings.Distance - stick.y * ZoomSpeed * dt, 2f, 10f);
				}
			}
			else if (wasZooming)
			{
				Main.SaveSettings();
			}
		}

		private static void Toggle()
		{
			_view = _view == View.Isometric ? View.ThirdPerson
				: _view == View.ThirdPerson && Main.Settings.ShoulderView ? View.Shoulder : View.Isometric;
			if (PadMenu.Instance != null)
			{
				PadMenu.Instance.ShowLabel();
			}
			if (_view != View.Isometric)
			{
				Activate(); // entre tercera persona y hombro ya está activa: solo se desliza
				return;
			}
			Transform character = GameApi.Character;
			Deactivate();
			if (character != null)
			{
				GameApi.SetRigTarget(_rig, character.position);
			}
			if (_switchedCursor)
			{
				GameApi.SetCursorMode(true);
				_switchedCursor = false;
			}
		}

		private static void Activate()
		{
			Transform character = GameApi.Character;
			if (IsActive || character == null || GameApi.CameraOf(_rig) == null)
			{
				return;
			}
			CinematicBridge.TakeOver();
			_yaw = character.eulerAngles.y;
			_pitch = Main.Settings.Pitch;
			_distance = WantedDistance;
			_side = WantedSide;
			_lastPosition = character.position;
			_lookX = 0f;
			_lookY = 0f;
			_recenter = false;
			_hasClean = false;
			_lensSaved = GameApi.ReadLens(_rig, out _savedFov, out _savedNear, out _savedFar);
			IsActive = true;
			RefreshScenery();
			if (Main.Settings.DirectControl && GameApi.SetCursorMode(false))
			{
				_switchedCursor = true;
			}
			if (PadMenu.Instance != null)
			{
				PadMenu.Instance.ShowHintOnce();
			}
		}

		private static void Deactivate()
		{
			if (!IsActive)
			{
				return;
			}
			IsActive = false;
			Scenery.Leave();
			RestoreRig();
			if (_lensSaved && _rig as Component != null)
			{
				GameApi.WriteLens(_rig, _savedFov, _savedNear, _savedFar);
			}
			_lensSaved = false;
		}

		/// Aplica al momento un cambio en las opciones de escenario.
		public static void RefreshScenery()
		{
			Transform character = GameApi.Character;
			if (!IsActive || character == null)
			{
				return;
			}
			try
			{
				Scenery.Enter(_rig);
			}
			catch (Exception ex)
			{
				Main.WriteLog("Scenery", ex);
			}
		}

		public static void Shutdown()
		{
			_view = View.Isometric;
			Deactivate();
			PartyBar.Release();
		}

		private static void RestoreRig()
		{
			Component rig = _rig as Component;
			if (_hasClean && rig != null)
			{
				rig.transform.position = _cleanPosition;
				rig.transform.rotation = _cleanRotation;
			}
			_hasClean = false;
		}

		public static void BeforeRig(object instance)
		{
			if (!ReferenceEquals(instance, _rig))
			{
				Deactivate(); // otra escena: se retoma sola con la cámara nueva
				_calmTime = 0f;
				_rig = instance;
				UnitColliders.Clear();
				CinematicBridge.TryAttach(Main.Harmony);
			}
			if (!IsActive)
			{
				return;
			}
			// Se mide con las dos posiciones del mismo frame, antes de deshacer la nuestra.
			Component rig = (Component)instance;
			Camera camera = GameApi.CameraOf(instance);
			if (camera != null)
			{
				Quaternion inverse = Quaternion.Inverse(rig.transform.rotation);
				_cameraOffset = inverse * (camera.transform.position - rig.transform.position);
				_cameraRotation = inverse * camera.transform.rotation;
			}
			RestoreRig();
		}

		public static void AfterRig(object instance)
		{
			if (!IsActive || !ReferenceEquals(instance, _rig))
			{
				return;
			}
			// Se comprueba aquí también: el modo puede haber cambiado a mitad de frame.
			Transform character = GameApi.Character;
			if (character == null || GameApi.InCombat || !GameApi.Exploring(instance))
			{
				Deactivate();
				return;
			}
			Settings s = Main.Settings;
			float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
			Vector3 position = character.position;
			UpdateLook(s, character.eulerAngles.y, position, dt);

			Vector3 pivot = position + Vector3.up * s.ShoulderHeight;
			Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
			_side += (WantedSide - _side) * (1f - Mathf.Exp(-PullInRate * dt));
			if (Mathf.Abs(_side) > 0.01f)
			{
				Vector3 side = rotation * Vector3.right * Mathf.Sign(_side);
				float offset = Mathf.Abs(_side);
				pivot = pivot + side * (s.Collision ? FreeDistance(pivot, side, offset, 0f) : offset);
			}
			Vector3 back = Quaternion.Euler(Mathf.Max(_pitch, MinOrbit), _yaw, 0f) * Vector3.back;
			float wanted = s.Collision ? FreeDistance(pivot, back, WantedDistance, MinCollisionDistance) : WantedDistance;
			_distance += (wanted - _distance) * (1f - Mathf.Exp(-(wanted < _distance ? PullInRate : PullOutRate) * dt));

			Transform rig = ((Component)instance).transform;
			_cleanPosition = rig.position;
			_cleanRotation = Quaternion.Euler(rig.eulerAngles.x, _yaw, 0f);
			_hasClean = true;
			GameApi.SetRigYaw(instance, _yaw);

			// La cámara cuelga del rig: se mueve el rig para que ella caiga donde queremos.
			Quaternion rigRotation = rotation * Quaternion.Inverse(_cameraRotation);
			rig.rotation = rigRotation;
			rig.position = pivot + back * _distance - rigRotation * _cameraOffset;
			HoldLens();
			Scenery.Hold();
		}

		public static void HoldLens()
		{
			if (IsActive && _lensSaved)
			{
				GameApi.WriteLens(_rig, Main.Settings.Fov, NearClip, _savedFar);
			}
		}

		public static void FixScreenBasis(object instance)
		{
			if (IsActive && ReferenceEquals(instance, _rig))
			{
				Quaternion flat = Quaternion.Euler(0f, _yaw, 0f);
				GameApi.SetScreenBasis(instance, flat * Vector3.right, flat * Vector3.forward);
			}
		}

		private static void UpdateLook(Settings s, float facing, Vector3 position, float dt)
		{
			float x, y;
			Vector2 stick = Patches.Stick;
			x = stick.x;
			y = stick.y;
			Stick.Shape(ref x, ref y, s.Deadzone, s.Curve);
			if (PadMenu.IsOpen || Gesture.Down)
			{
				_waitCenter = true; // tras un gesto, el stick no mira hasta volver al centro
			}
			else if (x == 0f && y == 0f)
			{
				_waitCenter = false;
			}
			if (_waitCenter)
			{
				x = 0f;
				y = 0f;
			}
			bool looking = x != 0f || y != 0f;
			float blend = s.Smoothing <= 0.001f ? 1f : 1f - Mathf.Exp(-dt / s.Smoothing);
			_lookX += (x - _lookX) * blend;
			_lookY += (y - _lookY) * blend;
			_yaw += _lookX * (s.InvertX ? -1f : 1f) * s.RotateSpeed * dt;
			_pitch = Mathf.Clamp(_pitch - _lookY * (s.InvertY ? -1f : 1f) * s.PitchSpeed * dt,
				MinPitch, MaxPitch);

			float speed = (position - _lastPosition).magnitude / Mathf.Max(dt, 0.001f);
			_lastPosition = position;
			_sinceLook = looking ? 0f : _sinceLook + dt;
			if (looking)
			{
				_recenter = false;
			}
			float gap = Mathf.Abs(Mathf.DeltaAngle(_yaw, facing));
			if (_recenter)
			{
				_yaw = Mathf.MoveTowardsAngle(_yaw, facing, RecenterSpeed * dt);
				_pitch = Mathf.MoveTowards(_pitch, s.Pitch, 90f * dt);
				_recenter = Mathf.Abs(Mathf.DeltaAngle(_yaw, facing)) > 0.5f;
			}
			else if (s.AutoFollow > 0f && _sinceLook > 0.8f && speed > 0.5f && speed < 30f && gap < 130f)
			{
				_yaw = Mathf.MoveTowardsAngle(_yaw, facing, s.AutoFollow * dt); // no gira al andar hacia la cámara
			}
		}

		/// Distancia libre desde el personaje: el obstáculo más cercano, ignorando personajes.
		private static float FreeDistance(Vector3 from, Vector3 direction, float max, float min)
		{
			float best = max;
			int count = Physics.SphereCastNonAlloc(from, CameraRadius, direction, Hits, max, RaycastLayers, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < count; i++)
			{
				// distance == 0: ya tocaba la pared al empezar; de ese caso se encarga el rayo.
				if (Hits[i].distance > 0f && Hits[i].distance < best && !IsUnit(Hits[i].collider))
				{
					best = Hits[i].distance;
				}
			}
			count = Physics.RaycastNonAlloc(from, direction, Hits, max + CameraRadius, RaycastLayers, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < count; i++)
			{
				float d = Hits[i].distance - CameraRadius;
				if (d < best && !IsUnit(Hits[i].collider))
				{
					best = d;
				}
			}
			return Mathf.Max(min, best);
		}

		private static bool IsUnit(Collider collider)
		{
			int id = collider.GetInstanceID();
			bool unit;
			if (UnitColliders.TryGetValue(id, out unit))
			{
				return unit;
			}
			foreach (MonoBehaviour behaviour in collider.GetComponentsInParent<MonoBehaviour>())
			{
				for (Type t = behaviour == null ? null : behaviour.GetType(); t != null && !unit; t = t.BaseType)
				{
					unit = t.Name.EndsWith("UnitEntityView", StringComparison.Ordinal);
				}
			}
			if (UnitColliders.Count > 2000)
			{
				UnitColliders.Clear();
			}
			UnitColliders[id] = unit;
			return unit;
		}
	}
}
