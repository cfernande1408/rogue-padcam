using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace RoguePadCam
{
	/// Todo lo que el mod necesita de Rogue Trader, resuelto por nombre una sola vez.
	/// Sin referencias a las DLL del juego: si algo cambia, se apunta en Missing y el resto sigue.
	public static class GameApi
	{
		private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

		public static readonly List<string> Missing = new List<string>();

		public static Type WallFader;
		public static MethodInfo PartyBarHide;
		private static Type _textBox;
		private static MemberInfo _textModel, _textActive, _textActiveValue, _textArea;
		public static MethodInfo RigUpdate, RigScreenBasis, RigWorldToViewport, TickZoom, RightStick, RotateToggle;

		private static MemberInfo _gameInstance, _mode, _player, _inCombat, _selection, _firstSelected, _mainCharacter, _rotateMode;
		private static MemberInfo _rigCamera, _rigZoom, _targetRotate, _targetPosition, _hardBind, _right, _up;
		private static MemberInfo _virtualCamera, _lens, _lensFov, _lensNear, _lensFar;
		private static MemberInfo _ui, _isSurface, _hasDialog, _fullScreen;
		private static MemberInfo _layerInstance, _cursorEnabled;
		private static MethodInfo _switchCursor, _getAxis;
		private static MemberInfo _gamePad, _gamePadPlayer;
		private const int RightStickX = 2; // acciones del juego en Rewired
		private const int RightStickY = 3;
		private static readonly List<object> PlayModes = new List<object>();
		private static readonly List<object> SceneModes = new List<object>();
		private static object _cutsceneMode;
		private static MemberInfo _scrolling;
		private static readonly Dictionary<Type, MemberInfo> ViewTransforms = new Dictionary<Type, MemberInfo>();

		public static void Init()
		{
			Missing.Clear();
			PlayModes.Clear();
			SceneModes.Clear();
			Type game = Find("Kingmaker.Game");
			_gameInstance = Need(game, "Instance");
			_mode = Need(game, "CurrentMode");
			_player = Need(game, "Player");
			_selection = Need(game, "SelectionCharacter");
			_inCombat = Need(TypeOf(_player), "IsInCombat");
			_mainCharacter = Need(TypeOf(_player), "MainCharacterEntity");
			_rotateMode = Need(TypeOf(_player), "IsCameraRotateMode");
			_firstSelected = Need(TypeOf(_selection), "FirstSelectedUnit");
			// Solo exploración normal (y su pausa). En diálogos, cinemáticas y mapas manda la cámara del juego.
			Type modes = Find("Kingmaker.GameModes.GameModeType");
			foreach (string name in new[] { "Default", "Pause" })
			{
				object mode = Get(Need(modes, name), null);
				if (mode != null)
				{
					PlayModes.Add(mode);
				}
			}
			foreach (string name in new[] { "Dialog", "Cutscene" })
			{
				object mode = Get(Member(modes, name), null);
				if (mode != null)
				{
					SceneModes.Add(mode);
				}
			}

			_cutsceneMode = Get(Member(modes, "Cutscene"), null);

			Type rig = Find("Kingmaker.View.CameraRig");
			_scrolling = Need(rig, "IsScrollingByRoutine");
			RigUpdate = NeedMethod(rig, "UpdateInternal", null);
			RigScreenBasis = NeedMethod(rig, "FigureOutScreenBasis", null);
			RigWorldToViewport = NeedMethod(rig, "WorldToViewport", new[] { typeof(Vector3) });
			_rigCamera = Need(rig, "Camera");
			_rigZoom = Need(rig, "CameraZoom");
			_targetRotate = Need(rig, "m_TargetRotate");
			_targetPosition = Need(rig, "m_TargetPosition");
			_hardBind = Need(rig, "m_HardBindPositionEnabled");
			_right = Need(rig, "Right");
			_up = Need(rig, "Up");

			Type zoom = Find("Kingmaker.View.CameraZoom");
			TickZoom = NeedMethod(zoom, "TickZoom", null);
			_virtualCamera = Need(zoom, "m_VirtualCamera");
			_lens = Need(TypeOf(_virtualCamera), "m_Lens");
			_lensFov = Need(TypeOf(_lens), "FieldOfView");
			_lensNear = Need(TypeOf(_lens), "NearClipPlane");
			_lensFar = Need(TypeOf(_lens), "FarClipPlane");
			WallFader = Find("Owlcat.Runtime.Visual.OcclusionGeometryClip.OcclusionGeometryClipCamera");

			Type ui = Find("Kingmaker.Code.UI.MVVM.RootUIContext");
			_ui = Need(ui, "Instance");
			_isSurface = Need(ui, "IsSurface");
			_hasDialog = Need(ui, "HasDialog");
			_fullScreen = Need(ui, "FullScreenUIType");

			_gamePad = Need(Find("Owlcat.Runtime.UI.ConsoleTools.GamepadInput.GamePad"), "Instance");
			_gamePadPlayer = Need(TypeOf(_gamePad), "Player");

			Type layer = Find("Kingmaker.Code.UI.MVVM.View.Surface.InputLayers.SurfaceMainInputLayer");
			RightStick = NeedMethod(layer, "OnMoveRightStick", null);
			RotateToggle = NeedMethod(Find("Kingmaker.Code.UI.MVVM.View.SurfaceCombat.Console.SurfaceHUDConsoleView"), "ChangeCameraRotateMode", null);
			_layerInstance = Need(layer, "Instance");
			_switchCursor = NeedMethod(layer, "SwitchCursorEnabled", Type.EmptyTypes);
			PartyBarHide = NeedMethod(Find("Kingmaker.Code.UI.MVVM.View.Party.Console.PartyConsoleView"), "HideAnimation", new[] { typeof(bool) });
			_textBox = Find("Kingmaker.Code.UI.MVVM.View.Overtips.CommonOvertipParts.OvertipBarkBlockView");
			_textModel = Need(_textBox, "ViewModel");
			_textActive = Need(TypeOf(_textModel), "IsBarkActive");
			_textActiveValue = Need(TypeOf(_textActive), "Value");
			_textArea = Need(_textBox, "m_BarkContainer");
			_cursorEnabled = Member(layer, "CursorEnabled") ?? Need(layer, "m_CursorEnabled");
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
			Missing.Add(name);
			return null;
		}

		private static MemberInfo Member(Type type, string name)
		{
			for (Type t = type; t != null; t = t.BaseType)
			{
				foreach (MemberInfo member in t.GetMember(name, MemberTypes.Field | MemberTypes.Property, All))
				{
					return member;
				}
			}
			return null;
		}

		private static MemberInfo Need(Type type, string name)
		{
			MemberInfo member = Member(type, name);
			if (member == null && type != null)
			{
				Missing.Add(type.Name + "." + name);
			}
			return member;
		}

		private static MethodInfo NeedMethod(Type type, string name, Type[] args)
		{
			for (Type t = type; t != null; t = t.BaseType)
			{
				foreach (MethodInfo method in t.GetMethods(All))
				{
					if (method.Name == name && !method.IsAbstract && (args == null || SameArgs(method, args)))
					{
						return method;
					}
				}
			}
			if (type != null)
			{
				Missing.Add(type.Name + "." + name + "()");
			}
			return null;
		}

		private static bool SameArgs(MethodInfo method, Type[] args)
		{
			ParameterInfo[] parameters = method.GetParameters();
			if (parameters.Length != args.Length)
			{
				return false;
			}
			for (int i = 0; i < args.Length; i++)
			{
				if (parameters[i].ParameterType != args[i])
				{
					return false;
				}
			}
			return true;
		}

		private static Type TypeOf(MemberInfo member)
		{
			FieldInfo field = member as FieldInfo;
			if (field != null)
			{
				return field.FieldType;
			}
			PropertyInfo property = member as PropertyInfo;
			return property != null ? property.PropertyType : null;
		}

		private static object Get(MemberInfo member, object owner)
		{
			FieldInfo field = member as FieldInfo;
			if (field != null)
			{
				return owner == null && !field.IsStatic ? null : field.GetValue(owner);
			}
			PropertyInfo property = member as PropertyInfo;
			MethodInfo getter = property != null ? property.GetGetMethod(true) : null;
			return getter == null || (owner == null && !getter.IsStatic) ? null : getter.Invoke(owner, null);
		}

		private static void Set(MemberInfo member, object owner, object value)
		{
			FieldInfo field = member as FieldInfo;
			if (field != null)
			{
				field.SetValue(owner, value);
				return;
			}
			PropertyInfo property = member as PropertyInfo;
			MethodInfo setter = property != null ? property.GetSetMethod(true) : null;
			if (setter != null)
			{
				setter.Invoke(owner, new[] { value });
			}
		}

		private static bool True(MemberInfo member, object owner)
		{
			object value = Get(member, owner);
			return value is bool && (bool)value;
		}

		private static object Game
		{
			get { return Get(_gameInstance, null); }
		}

		public static void HidePartyBar(object bar, bool hide)
		{
			if (PartyBarHide != null)
			{
				PartyBarHide.Invoke(bar, new object[] { hide });
			}
		}

		/// Cajas de los textos que flotan ahora sobre objetos y personajes.
		public static IEnumerable<RectTransform> ActiveTexts()
		{
			if (_textBox == null)
			{
				yield break;
			}
			foreach (UnityEngine.Object box in UnityEngine.Object.FindObjectsOfType(_textBox))
			{
				if (True(_textActiveValue, Get(_textActive, Get(_textModel, box))))
				{
					RectTransform area = Get(_textArea, box) as RectTransform;
					if (area != null)
					{
						yield return area;
					}
				}
			}
		}

		public static bool InCombat
		{
			get
			{
				object game = Game;
				return game != null && True(_inCombat, Get(_player, game));
			}
		}

		/// Escena con el control bloqueado: cinemáticas, y también palancas, puertas y mecanismos.
		public static bool InCutscene
		{
			get
			{
				object game = Game;
				return game != null && _cutsceneMode != null && Equals(Get(_mode, game), _cutsceneMode);
			}
		}

		/// Escena en la que se ve a los personajes: ni mapas ni pantallas completas.
		public static bool CutsceneOnFoot
		{
			get
			{
				object ui = InCutscene ? Get(_ui, null) : null;
				object full = ui == null ? null : Get(_fullScreen, ui);
				return ui != null && (_isSurface == null || True(_isSurface, ui)) && (full == null || Convert.ToInt32(full) == 0);
			}
		}

		public static bool ReadRigTarget(object rig, out Vector3 target)
		{
			object value = rig == null ? null : Get(_targetPosition, rig);
			target = value is Vector3 ? (Vector3)value : Vector3.zero;
			return value is Vector3;
		}

		/// El juego está llevando la cámara a algún sitio.
		public static bool CameraTravelling(object rig)
		{
			return rig != null && True(_scrolling, rig);
		}

		public static bool InScene
		{
			get
			{
				object game = Game;
				return game != null && (SceneModes.Contains(Get(_mode, game)) || True(_hasDialog, Get(_ui, null)));
			}
		}

		/// Stick derecho en modo girar (no desplazar), que es lo que R3 alterna en el juego.
		public static void UseRotateMode()
		{
			object game = Game;
			object player = game == null ? null : Get(_player, game);
			if (player != null && _rotateMode != null && !True(_rotateMode, player))
			{
				Set(_rotateMode, player, true);
			}
		}

		/// Exploración a pie, sin diálogo, menú, cinemática ni mapa. No mira el combate.
		public static bool Exploring(object rig)
		{
			object game = Game;
			if (game == null || rig == null || !PlayModes.Contains(Get(_mode, game)) || True(_hardBind, rig))
			{
				return false;
			}
			object ui = Get(_ui, null);
			if (ui == null)
			{
				return false;
			}
			object full = Get(_fullScreen, ui);
			return (_isSurface == null || True(_isSurface, ui)) && !True(_hasDialog, ui)
				&& (full == null || Convert.ToInt32(full) == 0);
		}

		/// Modelo del personaje controlado (o el protagonista si no hay selección).
		public static Transform Character
		{
			get
			{
				object game = Game;
				if (game == null)
				{
					return null;
				}
				return ViewOf(Get(_firstSelected, Get(_selection, game))) ?? ViewOf(Get(_mainCharacter, Get(_player, game)));
			}
		}

		private static Transform ViewOf(object unit)
		{
			if (unit == null)
			{
				return null;
			}
			MemberInfo member;
			if (!ViewTransforms.TryGetValue(unit.GetType(), out member))
			{
				member = Need(unit.GetType(), "ViewTransform");
				ViewTransforms[unit.GetType()] = member;
			}
			Transform view = Get(member, unit) as Transform;
			return view == null ? null : view; // null de verdad si Unity ya lo destruyó
		}

		public static Camera CameraOf(object rig)
		{
			return Get(_rigCamera, rig) as Camera;
		}

		/// Orienta la cámara del juego como la nuestra, para que el stick izquierdo mueva según lo que se ve.
		public static void SetRigYaw(object rig, float yaw)
		{
			object value = Get(_targetRotate, rig);
			if (value is Vector3)
			{
				Vector3 rotation = (Vector3)value;
				rotation.y = yaw;
				Set(_targetRotate, rig, rotation);
			}
		}

		public static void SetRigTarget(object rig, Vector3 position)
		{
			if (_targetPosition != null)
			{
				Set(_targetPosition, rig, position);
			}
		}

		public static void SetScreenBasis(object rig, Vector3 right, Vector3 up)
		{
			Set(_right, rig, right);
			Set(_up, rig, up);
		}

		/// Lee o escribe el objetivo de la cámara virtual. Nunca toca la posición ni los límites del zoom.
		public static bool ReadLens(object rig, out float fov, out float near, out float far)
		{
			fov = 0f;
			near = 0f;
			far = 0f;
			object vcam = Get(_virtualCamera, Get(_rigZoom, rig));
			object lens = vcam == null ? null : Get(_lens, vcam);
			if (lens != null && _lensFov != null && _lensNear != null && _lensFar != null)
			{
				fov = (float)Get(_lensFov, lens);
				near = (float)Get(_lensNear, lens);
				far = (float)Get(_lensFar, lens);
				return true;
			}
			Camera camera = CameraOf(rig);
			if (camera == null)
			{
				return false;
			}
			fov = camera.fieldOfView;
			near = camera.nearClipPlane;
			far = camera.farClipPlane;
			return true;
		}

		public static void WriteLens(object rig, float fov, float near, float far)
		{
			object vcam = Get(_virtualCamera, Get(_rigZoom, rig));
			object lens = vcam == null ? null : Get(_lens, vcam);
			if (lens != null && _lensFov != null && _lensNear != null && _lensFar != null)
			{
				Set(_lensFov, lens, fov);
				Set(_lensNear, lens, near);
				Set(_lensFar, lens, far);
				Set(_lens, vcam, lens);
			}
			Camera camera = CameraOf(rig);
			if (camera != null)
			{
				camera.fieldOfView = fov;
				camera.nearClipPlane = near;
				camera.farClipPlane = far;
			}
		}

		/// El mismo cambio que hace L3: cursor <-> mover al personaje. Devuelve true si ha cambiado algo.
		public static bool SetCursorMode(bool cursor)
		{
			object layer = Get(_layerInstance, null);
			object current = layer == null ? null : Get(_cursorEnabled, layer);
			if (_switchCursor == null || !(current is bool) || (bool)current == cursor)
			{
				return false;
			}
			_switchCursor.Invoke(layer, null);
			return true;
		}

		/// Stick derecho leído del mando directamente: en las escenas el juego no reparte los controles.
		public static Vector2 RawRightStick()
		{
			object player = Get(_gamePadPlayer, Get(_gamePad, null));
			if (player == null)
			{
				return new Vector2(0f, 0f);
			}
			if (_getAxis == null)
			{
				_getAxis = player.GetType().GetMethod("GetAxis", new[] { typeof(int) });
			}
			return _getAxis == null ? new Vector2(0f, 0f)
				: new Vector2((float)_getAxis.Invoke(player, new object[] { RightStickX }), (float)_getAxis.Invoke(player, new object[] { RightStickY }));
		}
	}
}
