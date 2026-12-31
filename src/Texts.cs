using UnityEngine;

namespace RoguePadCam
{
	/// Textos en inglés, o en español si el sistema está en español o se elige en el menú.
	public static class Texts
	{
		private static bool Spanish
		{
			get
			{
				int language = Main.Settings.Language;
				return language == 2 || (language == 0 && Application.systemLanguage.ToString() == "Spanish");
			}
		}

		public static string T(string english, string spanish)
		{
			return Spanish ? spanish : english;
		}
	}
}
