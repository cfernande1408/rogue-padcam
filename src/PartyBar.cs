using UnityEngine;

namespace RoguePadCam
{
	/// Retratos del grupo: en tercera persona los textos flotantes caen debajo de ellos y no se leen.
	/// Usa la función del propio juego para esconder la barra, así que respeta sus menús y su fundido.
	public static class PartyBar
	{
		public const int Always = 0;
		public const int AutoHide = 1;
		public const int Hidden = 2;

		private const float CheckEvery = 0.1f;
		private const float ComeBackDelay = 0.4f;
		private const float Margin = 0.01f; // parte de la pantalla

		private static readonly Vector3[] Corners = new Vector3[4];
		private static Component _bar;
		private static bool _gameHides;
		private static bool _hiding;
		private static float _nextCheck;
		private static float _freeTime;

		public static string Status
		{
			get
			{
				switch (Main.Settings.PartyBar)
				{
					case Always: return Texts.T("Always visible", "Siempre visible");
					case Hidden: return Texts.T("Hidden", "Oculta");
					default: return Texts.T("Hides over text", "Se aparta si tapa texto");
				}
			}
		}

		/// El juego decide esconder o enseñar la barra: se apunta y, si toca, se mantiene escondida.
		public static void OnGameHides(object bar, ref bool hide)
		{
			_bar = bar as Component;
			_gameHides = hide;
			hide = hide || _hiding;
		}

		public static void Tick(float dt)
		{
			if (!ThirdPersonCamera.IsActive || Main.Settings.PartyBar == Always)
			{
				Release();
				return;
			}
			if (Main.Settings.PartyBar == Hidden)
			{
				Apply(true);
				return;
			}
			_freeTime += dt;
			_nextCheck -= dt;
			if (_nextCheck <= 0f)
			{
				_nextCheck = CheckEvery;
				if (TextUnderBar())
				{
					_freeTime = 0f;
					Apply(true);
				}
			}
			if (_hiding && _freeTime > ComeBackDelay)
			{
				Apply(false);
			}
		}

		public static void Release()
		{
			Apply(false);
			_nextCheck = 0f;
		}

		private static void Apply(bool hide)
		{
			if (_hiding == hide || (hide && _bar == null))
			{
				return;
			}
			_hiding = hide;
			if (_bar != null)
			{
				GameApi.HidePartyBar(_bar, _gameHides); // pasa por OnGameHides
			}
		}

		private static bool TextUnderBar()
		{
			Rect bar, text;
			if (_bar == null || _gameHides || !OnScreen(_bar.transform as RectTransform, out bar))
			{
				return false;
			}
			bar = new Rect(bar.x - Margin * Screen.width, bar.y - Margin * Screen.height,
				bar.width + 2f * Margin * Screen.width, bar.height + 2f * Margin * Screen.height);
			foreach (RectTransform box in GameApi.ActiveTexts())
			{
				if (Visible(box) && OnScreen(box, out text) && Overlap(bar, text))
				{
					return true;
				}
			}
			return false;
		}

		// Un texto fuera de la vista conserva su última posición, pero con sus padres transparentes.
		private static bool Visible(Component box)
		{
			foreach (CanvasGroup group in box.GetComponentsInParent<CanvasGroup>())
			{
				if (group.alpha < 0.05f)
				{
					return false;
				}
			}
			return true;
		}

		private static bool OnScreen(RectTransform box, out Rect area)
		{
			area = new Rect(0f, 0f, 0f, 0f);
			Canvas canvas = box == null ? null : box.GetComponentInParent<Canvas>();
			if (canvas == null)
			{
				return false;
			}
			canvas = canvas.rootCanvas;
			Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
			box.GetWorldCorners(Corners);
			float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
			foreach (Vector3 corner in Corners)
			{
				Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, corner);
				x0 = Mathf.Min(x0, point.x);
				y0 = Mathf.Min(y0, point.y);
				x1 = Mathf.Max(x1, point.x);
				y1 = Mathf.Max(y1, point.y);
			}
			area = new Rect(x0, y0, x1 - x0, y1 - y0);
			return area.width > 1f && area.height > 1f;
		}

		private static bool Overlap(Rect a, Rect b)
		{
			return a.x < b.x + b.width && b.x < a.x + a.width && a.y < b.y + b.height && b.y < a.y + a.height;
		}
	}
}
