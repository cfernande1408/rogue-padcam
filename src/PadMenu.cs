using System;
using UnityEngine;

namespace RoguePadCam
{
	/// Menú de ajustes manejado solo con el stick derecho y el botón del mod.
	/// No usa A/B ni la cruceta para no disparar acciones del juego.
	public class PadMenu : MonoBehaviour
	{
		private class Row
		{
			public string Name;
			public Func<Settings, string> Show;
			public Action<Settings, int> Change;
		}

		private static readonly int[] Buttons = { 339, 338, 336, 335, 334 };
		private static readonly string[] ButtonNames = { "R3", "L3", "View", "RB", "LB" };


		private static readonly string[] LanguageNames = { "Auto", "English", "Español" };

		private const float RowHeight = 33f;
		private const float Width = 860f;
		private const float HintTime = 7f;
		private const float LabelTime = 2f;

		public static PadMenu Instance;
		public static bool IsOpen { get; private set; }

		private readonly StickRepeater _repeater = new StickRepeater();
		private Row[] _rows;
		private int _selected;
		private float _hintLeft;
		private float _labelLeft;
		private GUIStyle _left;
		private GUIStyle _right;
		private GUIStyle _center;

		public static int ButtonIndex(int keyCode)
		{
			return Array.IndexOf(Buttons, keyCode);
		}

		public static string ButtonName(int keyCode)
		{
			int i = ButtonIndex(keyCode);
			return i < 0 ? "?" : ButtonNames[i];
		}

		private static Row Num(string name, string format, string unit, float step, Func<Settings, float> get, Action<Settings, float> set)
		{
			return new Row
			{
				Name = name,
				Show = s => get(s).ToString(format) + unit,
				Change = (s, d) => set(s, get(s) + d * step)
			};
		}

		private static Row Flag(string name, Func<Settings, bool> get, Action<Settings, bool> set)
		{
			return new Row
			{
				Name = name,
				Show = s => get(s) ? Texts.T("Yes", "Sí") : "No",
				Change = (s, d) => set(s, !get(s))
			};
		}

		private void Awake()
		{
			useGUILayout = false;
			enabled = false;
			BuildRows();
		}

		private void BuildRows()
		{
			_rows = new[]
			{
				Num(Texts.T("Distance", "Distancia"), "0.0", " m", 0.25f, s => s.Distance, (s, v) => s.Distance = v),
				Num(Texts.T("Shoulder height", "Altura del hombro"), "0.0", " m", 0.1f, s => s.ShoulderHeight, (s, v) => s.ShoulderHeight = v),
				Num(Texts.T("Side offset", "Desplazamiento lateral"), "0.0", " m", 0.1f, s => s.ShoulderOffset, (s, v) => s.ShoulderOffset = v),
				Num(Texts.T("Starting angle", "Ángulo inicial"), "0", "°", 1f, s => s.Pitch, (s, v) => s.Pitch = v),
				Num(Texts.T("Field of view", "Campo de visión"), "0", "°", 1f, s => s.Fov, (s, v) => s.Fov = v),
				Num(Texts.T("Turn speed", "Velocidad de giro"), "0", "", 10f, s => s.RotateSpeed, (s, v) => s.RotateSpeed = v),
				Num(Texts.T("Vertical speed", "Velocidad vertical"), "0", "", 5f, s => s.PitchSpeed, (s, v) => s.PitchSpeed = v),
				Flag(Texts.T("Shoulder camera", "Cámara al hombro"), s => s.ShoulderView, (s, v) => s.ShoulderView = v),
				Num(Texts.T("Shoulder camera distance", "Distancia al hombro"), "0.0", " m", 0.1f, s => s.ShoulderDistance, (s, v) => s.ShoulderDistance = v),
				Num(Texts.T("Shoulder camera side", "Lado del hombro"), "0.0", " m", 0.1f, s => s.ShoulderSide, (s, v) => s.ShoulderSide = v),
				Flag(Texts.T("Invert horizontal", "Invertir horizontal"), s => s.InvertX, (s, v) => s.InvertX = v),
				Flag(Texts.T("Invert vertical", "Invertir vertical"), s => s.InvertY, (s, v) => s.InvertY = v),
				Num(Texts.T("Deadzone", "Zona muerta"), "0.00", "", 0.01f, s => s.Deadzone, (s, v) => s.Deadzone = v),
				Num(Texts.T("Stick curve", "Curva del stick"), "0.0", "", 0.1f, s => s.Curve, (s, v) => s.Curve = v),
				Num(Texts.T("Smoothing", "Suavizado"), "0.00", " s", 0.02f, s => s.Smoothing, (s, v) => s.Smoothing = v),
				Num(Texts.T("Follow while walking (0 = off)", "Seguir al caminar (0 = no)"), "0", "", 15f, s => s.AutoFollow, (s, v) => s.AutoFollow = v),
				Flag(Texts.T("Return after combat", "Volver tras el combate"), s => s.ReturnAfterCombat, (s, v) => s.ReturnAfterCombat = v),
				Flag(Texts.T("Direct character control", "Mover al personaje directamente"), s => s.DirectControl, (s, v) => s.DirectControl = v),
				Flag(Texts.T("Wall collision", "Colisión con paredes"), s => s.Collision, (s, v) => s.Collision = v),
				Flag(Texts.T("Solid walls", "Paredes sin transparencia"), s => s.SolidWalls, (s, v) => { s.SolidWalls = v; ThirdPersonCamera.RefreshScenery(); }),
				new Row
				{
					Name = Texts.T("Made-up ceiling (testing)", "Techo inventado (pruebas)"),
					Show = s => FakeCeiling.Status,
					Change = (s, d) => { s.FakeCeiling = !s.FakeCeiling; FakeCeiling.Forget(); }
				},
				new Row
				{
					Name = Texts.T("Made-up ceiling pattern", "Dibujo del techo inventado"),
					Show = s => FakeCeiling.PatternStatus,
					Change = (s, d) => FakeCeiling.NextPattern(d)
				},
				Num(Texts.T("Made-up ceiling brightness", "Brillo del techo inventado"), "0.0", "", 0.1f, s => s.CeilingBrightness, (s, v) => s.CeilingBrightness = v),
				new Row
				{
					Name = Texts.T("Made-up ceiling height", "Altura del techo inventado"),
					Show = s => s.CeilingHeight > 0f ? s.CeilingHeight.ToString("0") + " m" : Texts.T("Automatic", "Automática"),
					Change = (s, d) => s.CeilingHeight = s.CeilingHeight > 0f ? s.CeilingHeight + d : (d > 0 ? 3f : 0f)
				},
				new Row
				{
					Name = "Cinematic Camera",
					Show = s => CinematicBridge.Status,
					Change = (s, d) => { if (CinematicBridge.Attached) s.CinematicEverywhere = !s.CinematicEverywhere; }
				},
				new Row
				{
					Name = Texts.T("Mod button", "Botón del mod"),
					Show = s => ButtonName(s.ToggleButton),
					Change = (s, d) => s.ToggleButton = Buttons[(ButtonIndex(s.ToggleButton) + d + Buttons.Length) % Buttons.Length]
				},
				new Row
				{
					Name = Texts.T("Show camera name", "Mostrar nombre de la cámara"),
					Show = s => s.Label == 0 ? "No" : s.Label == 1 ? Texts.T("When it changes", "Al cambiar") : Texts.T("Always", "Siempre"),
					Change = (s, d) => s.Label = (s.Label + d + 3) % 3
				},
				new Row
				{
					Name = Texts.T("Language", "Idioma"),
					Show = s => LanguageNames[s.Language],
					Change = (s, d) => { s.Language = (s.Language + d + 3) % 3; BuildRows(); }
				},
				Num(Texts.T("Text size", "Tamaño del texto"), "0.0", "x", 0.1f, s => s.TextScale, (s, v) => s.TextScale = v),
				new Row
				{
					Name = Texts.T("Reset to defaults", "Restaurar valores"),
					Show = s => Texts.T("push right", "stick a la derecha"),
					Change = (s, d) => { if (d > 0) { Main.ResetSettings(); BuildRows(); ThirdPersonCamera.RefreshScenery(); } }
				}
			};
		}

		public void Open()
		{
			IsOpen = true;
			_hintLeft = 0f;
			enabled = true;
		}

		public void Close()
		{
			if (!IsOpen)
			{
				return;
			}
			IsOpen = false;
			Main.SaveSettings();
		}

		public void ShowHintOnce()
		{
			if (Main.Settings.HintShown)
			{
				return;
			}
			Main.Settings.HintShown = true;
			Main.SaveSettings();
			_hintLeft = HintTime;
			enabled = true;
		}

		public void ShowLabel()
		{
			if (Main.Settings.Label == 1)
			{
				_labelLeft = LabelTime;
				enabled = true;
			}
		}

		public void KeepLabel()
		{
			if (Main.Settings.Label == 2)
			{
				enabled = true;
			}
		}

		private void DrawLabel(float w, float h)
		{
			bool always = Main.Settings.Label == 2;
			string name = always || (Main.Settings.Label == 1 && _labelLeft > 0f) ? ThirdPersonCamera.CurrentName : null;
			if (name == null)
			{
				return;
			}
			// Fija en la esquina; al cambiar, centrada bajo los retratos.
			Rect box = always ? new Rect(30f, 30f, 330f, 46f) : new Rect((w - 420f) / 2f, h * 0.2f, 420f, 56f);
			Fill(box, new Color(0f, 0f, 0f, always ? 0.55f : 0.8f));
			GUI.Label(box, name, _center);
		}

		private void OnDestroy()
		{
			IsOpen = false;
		}

		public void Navigate(float x, float y, float dt)
		{
			int dx, dy;
			_repeater.Update(x, y, dt, out dx, out dy);
			if (dy != 0)
			{
				_selected = (_selected - dy + _rows.Length) % _rows.Length;
			}
			if (dx != 0)
			{
				_rows[_selected].Change(Main.Settings, dx);
				Main.Settings.ClampAll();
			}
		}

		private void Update()
		{
			if (!IsOpen)
			{
				_hintLeft -= Time.unscaledDeltaTime;
				_labelLeft -= Time.unscaledDeltaTime;
				if (_hintLeft <= 0f && _labelLeft <= 0f && Main.Settings.Label != 2)
				{
					enabled = false;
				}
			}
		}

		private GUIStyle Style(TextAnchor anchor)
		{
			GUIStyle style = new GUIStyle(GUI.skin.label);
			style.fontSize = 25;
			style.alignment = anchor;
			style.wordWrap = false;
			style.normal.textColor = Color.white;
			return style;
		}

		private static void Fill(Rect rect, Color color)
		{
			Color old = GUI.color;
			GUI.color = color;
			GUI.DrawTexture(rect, Texture2D.whiteTexture);
			GUI.color = old;
		}

		private void OnGUI()
		{
			if (_left == null)
			{
				_left = Style(TextAnchor.MiddleLeft);
				_right = Style(TextAnchor.MiddleRight);
				_center = Style(TextAnchor.MiddleCenter);
			}
			Settings s = Main.Settings;
			string button = ButtonName(s.ToggleButton);
			float height = RowHeight * (_rows.Length + 2) + 20f;
			// Coordenadas pensadas para 1080p; se escalan a cualquier resolución sin salirse.
			float scale = Screen.height / 1080f * s.TextScale;
			if (IsOpen)
			{
				scale = Mathf.Min(scale, Screen.height * 0.98f / height);
			}
			Matrix4x4 old = GUI.matrix;
			GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
			float w = Screen.width / scale, h = Screen.height / scale;
			if (!IsOpen)
			{
				DrawLabel(w, h);
				if (_hintLeft <= 0f)
				{
					GUI.matrix = old;
					return;
				}
				Rect hint = new Rect((w - 1240f) / 2f, h * 0.12f, 1240f, 60f);
				Fill(hint, new Color(0f, 0f, 0f, 0.8f));
				GUI.Label(hint, Texts.T(
					button + ": switch view  ·  " + button + " + right stick: zoom / centre  ·  Hold " + button + ": settings",
					button + ": cambiar vista  ·  " + button + " + stick der.: zoom / centrar  ·  Mantener " + button + ": ajustes"), _center);
				GUI.matrix = old;
				return;
			}
			// A la izquierda, para ver el efecto en el personaje mientras se ajusta.
			Rect panel = new Rect(30f, (h - height) / 2f, Width, height);
			Fill(panel, new Color(0f, 0f, 0f, 0.85f));
			float y = panel.y + 10f;
			GUI.Label(new Rect(panel.x, y, Width, RowHeight), "Rogue PadCam 0.5.4", _center);
			y += RowHeight;
			for (int i = 0; i < _rows.Length; i++, y += RowHeight)
			{
				bool on = i == _selected;
				if (on)
				{
					Fill(new Rect(panel.x + 8f, y, Width - 16f, RowHeight), new Color(0.75f, 0.45f, 0.05f, 1f));
				}
				GUI.Label(new Rect(panel.x + 26f, y, Width - 52f, RowHeight), _rows[i].Name, _left);
				string value = _rows[i].Show(s);
				GUI.Label(new Rect(panel.x + 26f, y, Width - 52f, RowHeight), on ? "<  " + value + "  >" : value, _right);
			}
			GUI.Label(new Rect(panel.x, y, Width, RowHeight), Texts.T(
				"Right stick: select and change  ·  " + button + ": save and close",
				"Stick derecho: elegir y cambiar  ·  " + button + ": guardar y cerrar"), _center);
			GUI.matrix = old;
		}
	}
}
