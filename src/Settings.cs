using UnityEngine;
using UnityModManagerNet;

namespace RoguePadCam
{
	public class Settings : UnityModManager.ModSettings
	{
		public const int R3 = 339; // KeyCode.JoystickButton9
		private const int OldDefault = 334; // LB, que el juego usa para cambiar de objeto

		public float Distance = 4.5f;
		public float Pitch = 12f;
		public float RotateSpeed = 120f;
		public float PitchSpeed = 40f;

		public int ToggleButton = R3;
		public int Version; // 0 = guardado por la 0.1 o la 0.2
		public bool InvertX;
		public bool InvertY;
		public float Deadzone = 0.15f;
		public float Curve = 1.5f;
		public float Smoothing = 0.06f;
		public float Fov = 55f;
		public float ShoulderHeight = 1.6f;
		public float ShoulderOffset;
		public float AutoFollow;
		public bool ReturnAfterCombat = true;
		public bool Collision = true;
		public float TextScale = 1f;
		public bool DirectControl = true;
		public bool SolidWalls = true;
		public int Ceilings; // 0 no, 1 los de sombra, 2 todo lo oculto
		public bool FarDraw;
		public bool FakeCeiling;
		public float CeilingHeight; // 0 = automática
		public int Language; // 0 automático, 1 inglés, 2 español
		public bool HintShown;

		public void Migrate()
		{
			if (Version < 3 && ToggleButton == OldDefault)
			{
				ToggleButton = R3;
				HintShown = false; // vuelve a enseñar los controles, que han cambiado
			}
			if (Version < 4 && Ceilings == 1)
			{
				Ceilings = 0; // venía activado y enseñaba planchas negras junto a puertas y paredes
			}
			Version = 4;
		}

		public void ClampAll()
		{
			Distance = Mathf.Clamp(Distance, 2f, 10f);
			Pitch = Mathf.Clamp(Pitch, 0f, 45f);
			RotateSpeed = Mathf.Clamp(RotateSpeed, 30f, 300f);
			PitchSpeed = Mathf.Clamp(PitchSpeed, 10f, 120f);
			Deadzone = Mathf.Clamp(Deadzone, 0.05f, 0.4f);
			Curve = Mathf.Clamp(Curve, 1f, 3f);
			Smoothing = Mathf.Clamp(Smoothing, 0f, 0.3f);
			Fov = Mathf.Clamp(Fov, 40f, 90f);
			ShoulderHeight = Mathf.Clamp(ShoulderHeight, 0.8f, 2.6f);
			ShoulderOffset = Mathf.Clamp(ShoulderOffset, -1f, 1f);
			AutoFollow = Mathf.Clamp(AutoFollow, 0f, 180f);
			Ceilings = Ceilings < 0 || Ceilings > 2 ? 0 : Ceilings;
			Language = Language < 0 || Language > 2 ? 0 : Language;
			CeilingHeight = CeilingHeight < 2.5f ? 0f : Mathf.Clamp(CeilingHeight, 3f, 30f);
			TextScale = Mathf.Clamp(TextScale, 0.8f, 1.5f);
			if (PadMenu.ButtonIndex(ToggleButton) < 0)
			{
				ToggleButton = R3;
			}
		}
	}
}
