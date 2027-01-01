using System;

namespace RoguePadCam
{
	public enum PadAction { None, Tap, Hold, Recenter }

	/// Lógica del mando sin dependencias de Unity, para poder probarla sin el juego.
	public static class Stick
	{
		/// Zona muerta radial reescalada + curva de respuesta.
		public static void Shape(ref float x, ref float y, float deadzone, float curve)
		{
			float len = (float)Math.Sqrt(x * x + y * y);
			if (len <= deadzone || len < 0.0001f)
			{
				x = 0f;
				y = 0f;
				return;
			}
			float t = Math.Min(1f, (len - deadzone) / (1f - deadzone));
			float k = (float)Math.Pow(t, curve) / len;
			x *= k;
			y *= k;
		}
	}

	/// Un solo botón: toque, mantener, o botón + stick derecho.
	public class ButtonGesture
	{
		public const float HoldTime = 0.6f;
		private const float ChordThreshold = 0.5f;
		private const float ChordDelay = 0.18f; // un clic rápido cuenta como toque aunque el stick esté inclinado

		private float _time;
		private bool _used;
		private bool _recentered;
		private bool _blocked;

		public bool Down { get; private set; }
		public bool Zooming { get; private set; }

		public PadAction Update(bool pressed, bool allowed, bool chords, float x, float y, float dt)
		{
			if (!allowed)
			{
				_blocked = pressed;
				Down = false;
				Zooming = false;
				return PadAction.None;
			}
			if (_blocked)
			{
				_blocked = pressed;
				return PadAction.None;
			}
			if (!pressed)
			{
				bool tap = Down && !_used;
				Down = false;
				Zooming = false;
				return tap ? PadAction.Tap : PadAction.None;
			}
			if (!Down)
			{
				Down = true;
				_time = 0f;
				_used = false;
				_recentered = false;
			}
			else
			{
				_time += dt;
			}
			float ax = Math.Abs(x), ay = Math.Abs(y);
			if (chords && _time >= ChordDelay && Math.Max(ax, ay) > ChordThreshold)
			{
				_used = true;
				if (_recentered)
				{
					return PadAction.None;
				}
				if (Zooming || ay >= ax)
				{
					Zooming = true;
					return PadAction.None;
				}
				_recentered = true;
				return PadAction.Recenter;
			}
			if (_time >= ChordDelay && Math.Max(ax, ay) > ChordThreshold)
			{
				_used = true; // botón + stick es de otro (inclinar en Cinematic Camera): ni toque ni menú
			}
			Zooming = false;
			if (!_used && _time >= HoldTime)
			{
				_used = true;
				return PadAction.Hold;
			}
			return PadAction.None;
		}
	}

	/// Convierte el stick en pasos de menú con autorrepetición.
	public class StickRepeater
	{
		private int _dx, _dy;
		private float _wait;

		public void Update(float x, float y, float dt, out int dx, out int dy)
		{
			dx = 0;
			dy = 0;
			float ax = Math.Abs(x), ay = Math.Abs(y);
			int nx = ax > 0.5f && ax > ay ? Math.Sign(x) : 0;
			int ny = ay > 0.5f && ay >= ax ? Math.Sign(y) : 0;
			if (nx == 0 && ny == 0)
			{
				_dx = 0;
				_dy = 0;
				return;
			}
			if (nx != _dx || ny != _dy)
			{
				_dx = nx;
				_dy = ny;
				_wait = 0.4f;
			}
			else
			{
				_wait -= dt;
				if (_wait > 0f)
				{
					return;
				}
				_wait = 0.1f;
			}
			dx = nx;
			dy = ny;
		}
	}
}
