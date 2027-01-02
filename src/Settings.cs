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
		public bool CinematicEverywhere; // hasta la 0.5.8; ahora es CinematicUse
		public int CinematicUse; // 0 diálogos y escenas, 2 todo menos 3ª persona, 3 nunca
		public int SceneView; // escenas: 0 de cerca (Cinematic Camera), 1 al hombro, 2 isométrica
		public int Language; // 0 automático, 1 inglés, 2 español
		public bool ShoulderView = true;
		public float ShoulderDistance = 1.8f;
		public float ShoulderSide = 0.5f;
		public bool DialogueTilts = true; // R3 + arriba/abajo en diálogos: inclinar (no = zoom)
		public float DialogueAngle;
		public int PartyBar = 1; // retratos: 0 siempre, 1 se apartan si tapan un texto, 2 ocultos
		public int Label = 1; // cartel con la cámara: 0 no, 1 al cambiar, 2 siempre
		public bool HintShown;

		public void Migrate()
		{
			if (Version < 3 && ToggleButton == OldDefault)
			{
				ToggleButton = R3;
				HintShown = false; // vuelve a enseñar los controles, que han cambiado
			}
			if (Version < 5 && CinematicEverywhere)
			{
				CinematicUse = CinematicBridge.Everywhere;
			}
			CinematicEverywhere = false;
			if (Version < 6 && CinematicUse == CinematicBridge.OnlyDialogues)
			{
				CinematicUse = CinematicBridge.DialoguesAndScenes;
				SceneView = CinematicBridge.SceneIsometric;
			}
			Version = 6;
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
			Language = Language < 0 || Language > 2 ? 0 : Language;
			ShoulderDistance = Mathf.Clamp(ShoulderDistance, 1f, 3.5f);
			ShoulderSide = Mathf.Clamp(ShoulderSide, -1f, 1f);
			DialogueAngle = Mathf.Clamp(DialogueAngle, -12f, 56f);
			CinematicUse = CinematicUse < 0 || CinematicUse > 3 || CinematicUse == CinematicBridge.OnlyDialogues ? 0 : CinematicUse;
			SceneView = SceneView < 0 || SceneView > 2 ? 0 : SceneView;
			PartyBar = PartyBar < 0 || PartyBar > 2 ? 1 : PartyBar;
			Label = Label < 0 || Label > 2 ? 1 : Label;
			TextScale = Mathf.Clamp(TextScale, 0.8f, 1.5f);
			if (PadMenu.ButtonIndex(ToggleButton) < 0)
			{
				ToggleButton = R3;
			}
		}
	}
}
