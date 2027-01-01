using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace RoguePadCam
{
	/// Techo inventado: toma una losa del suelo de la sala, le da la vuelta y la repite a la altura de las paredes.
	/// No crea objetos ni toca los del juego; solo se dibuja mientras la tercera persona está activa.
	public static class FakeCeiling
	{
		private const float SearchRadius = 45f;
		private const float CoverRadius = 32f;
		private const int MaxSteps = 8;
		private const float RescanDistance = 12f;
		private const float RescanTime = 3f;
		private const int MaxPatterns = 6;
		private const int LastOpaqueQueue = 2500;

		private static readonly string[] ColorNames = { "_BaseColor", "_Color" };

		/// Una losa y cómo encaja con sus vecinas.
		private class Tile
		{
			public string Name;
			public float GroupArea;
			public float Distance;
			public MeshRenderer Renderer;
			public Vector3 Center;
			public float Top;
			public Vector3 StepA, StepB; // de una losa a la siguiente
		}

		// En lotes estáticos los vértices van respecto a la raíz del lote, no al objeto.
		private static readonly PropertyInfo BatchRoot =
			typeof(Renderer).GetProperty("staticBatchRootTransform", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly List<Tile> Tiles = new List<Tile>();
		private static Tile _tile;
		private static Mesh _mesh;
		private static Material[] _materials;
		private static MaterialPropertyBlock[] _properties;
		private static Matrix4x4 _matrix;
		private static int _firstSubMesh;
		private static float _brightness;
		private static int _pattern;

		private static Vector3 _scanPosition;
		private static float _scanTime = -100f;
		private static bool _scanned;
		private static float _floor;
		private static float _autoCeiling;

		public static string Status
		{
			get
			{
				if (!Main.Settings.FakeCeiling)
				{
					return "No";
				}
				return !_scanned ? Texts.T("Yes", "Sí") : _tile == null ? Texts.T("Nothing to copy here", "Aquí no hay losas")
					: Texts.T("Yes", "Sí") + " (" + (CeilingY - _floor).ToString("0") + " m)";
			}
		}

		public static string PatternStatus
		{
			get { return Tiles.Count == 0 ? "-" : (Main.Settings.CeilingPattern % Tiles.Count + 1) + " / " + Tiles.Count; }
		}

		public static void NextPattern(int step)
		{
			if (Tiles.Count > 0)
			{
				Main.Settings.CeilingPattern = (Main.Settings.CeilingPattern % Tiles.Count + step + Tiles.Count) % Tiles.Count;
			}
		}

		private static float CeilingY
		{
			get { return Main.Settings.CeilingHeight > 0f ? _floor + Main.Settings.CeilingHeight : _autoCeiling; }
		}

		public static void Forget()
		{
			Tiles.Clear();
			_tile = null;
			_scanned = false;
			_scanTime = -100f;
		}

		public static void Draw(Vector3 character, Vector3 camera)
		{
			bool moved = (character - _scanPosition).magnitude > RescanDistance || Mathf.Abs(character.y - _scanPosition.y) > 2f;
			if (!_scanned || (moved && Time.realtimeSinceStartup - _scanTime > RescanTime))
			{
				Scan(character);
			}
			if (Tiles.Count == 0)
			{
				return;
			}
			Tile tile = Tiles[Main.Settings.CeilingPattern % Tiles.Count];
			if (tile.Renderer == null)
			{
				Forget(); // la zona ha cambiado
				return;
			}
			if (tile != _tile || _brightness != Main.Settings.CeilingBrightness)
			{
				Prepare(tile);
			}
			float ceiling = CeilingY;
			if (_mesh == null || camera.y > ceiling - 0.3f)
			{
				return; // vista desde encima: taparía la sala
			}

			// Posición del personaje contada en losas, para que el dibujo no se mueva al andar.
			float a = tile.StepA.magnitude, b = tile.StepB.magnitude;
			Vector3 away = character - tile.Center;
			int fromA = Mathf.RoundToInt(Flat(away, tile.StepA) / (a * a));
			int fromB = Mathf.RoundToInt(Flat(away, tile.StepB) / (b * b));
			int stepsA = Mathf.Min(MaxSteps, Mathf.CeilToInt(CoverRadius / a));
			int stepsB = Mathf.Min(MaxSteps, Mathf.CeilToInt(CoverRadius / b));
			Matrix4x4 flip = Matrix4x4.identity;
			flip.m11 = -1f;
			flip.m13 = tile.Top + ceiling;
			for (int i = fromA - stepsA; i <= fromA + stepsA; i++)
			{
				for (int j = fromB - stepsB; j <= fromB + stepsB; j++)
				{
					flip.m03 = tile.StepA.x * i + tile.StepB.x * j;
					flip.m23 = tile.StepA.z * i + tile.StepB.z * j;
					Matrix4x4 matrix = flip * _matrix;
					for (int k = 0; k < _materials.Length; k++)
					{
						if (_materials[k] != null && _firstSubMesh + k < _mesh.subMeshCount)
						{
							Graphics.DrawMesh(_mesh, matrix, _materials[k], tile.Renderer.gameObject.layer, null, _firstSubMesh + k, _properties[k], false, true, true);
						}
					}
				}
			}
		}

		private static float Flat(Vector3 a, Vector3 b)
		{
			return a.x * b.x + a.z * b.z;
		}

		private static void Scan(Vector3 character)
		{
			bool sameFloor = _scanned && Mathf.Abs(character.y - _floor) < 4f;
			_scanned = true;
			_scanTime = Time.realtimeSinceStartup;
			_scanPosition = character;
			List<float> tops = new List<float>();
			Dictionary<string, Tile> groups = new Dictionary<string, Tile>();
			foreach (MeshRenderer renderer in UnityEngine.Object.FindObjectsOfType<MeshRenderer>())
			{
				if (!renderer.enabled || renderer.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)
				{
					continue;
				}
				Bounds bounds = renderer.bounds;
				float dx = Mathf.Max(0f, Mathf.Max(bounds.min.x - character.x, character.x - bounds.max.x));
				float dz = Mathf.Max(0f, Mathf.Max(bounds.min.z - character.z, character.z - bounds.max.z));
				float distance = Mathf.Max(dx, dz);
				float top = bounds.max.y - character.y;
				if (distance > SearchRadius)
				{
					continue;
				}
				// Paredes: nacen cerca del suelo y suben. Dan la altura del techo.
				if (distance < 25f && bounds.size.y > 3f && bounds.min.y < character.y + 2f && top > 4f && top < 40f)
				{
					tops.Add(character.y + top);
				}
				if (top > -1.5f && top < 1f && bounds.size.y < 1.5f)
				{
					AddTile(groups, renderer, bounds, distance);
				}
			}

			tops.Sort();
			float ceiling = tops.Count == 0 ? character.y + 8f
				: Mathf.Clamp(tops[(int)((tops.Count - 1) * 0.85f)], character.y + 5f, character.y + 22f);
			// En la misma planta solo sube: así no va dando saltos al andar.
			_autoCeiling = sameFloor ? Mathf.Max(_autoCeiling, ceiling) : ceiling;
			if (!sameFloor)
			{
				_floor = character.y;
			}
			if (sameFloor && _tile != null && _tile.Renderer != null)
			{
				return; // se mantiene el mismo dibujo en toda la planta
			}
			Tiles.Clear();
			Tiles.AddRange(groups.Values);
			Tiles.Sort((x, y) => y.GroupArea.CompareTo(x.GroupArea));
			if (Tiles.Count > MaxPatterns)
			{
				Tiles.RemoveRange(MaxPatterns, Tiles.Count - MaxPatterns);
			}
			_tile = null;
		}

		/// Agrupa losas iguales. Gana la que más suelo cubre, que es la más propia de la sala.
		private static void AddTile(Dictionary<string, Tile> groups, MeshRenderer renderer, Bounds bounds, float distance)
		{
			Vector3 side = renderer.transform.right;
			if (Mathf.Abs(side.y) > 0.7f)
			{
				side = renderer.transform.forward;
			}
			float length = (float)Math.Sqrt(side.x * side.x + side.z * side.z);
			if (length < 0.5f)
			{
				return;
			}
			float ux = side.x / length, uz = side.z / length;
			float width, depth;
			if (!TileMath.Solve(ux, uz, bounds.size.x, bounds.size.z, out width, out depth)
				|| Mathf.Min(width, depth) < 1.9f || Mathf.Max(width, depth) > 14f || Mathf.Max(width, depth) > 2.5f * Mathf.Min(width, depth))
			{
				return;
			}
			Material[] materials = renderer.sharedMaterials;
			if (materials.Length == 0 || materials[0] == null || materials[0].renderQueue > LastOpaqueQueue)
			{
				return;
			}
			string name = TileMath.BaseName(renderer.name) + "|" + materials[0].name + "|" + Mathf.RoundToInt(width * 2f) + "x" + Mathf.RoundToInt(depth * 2f);
			Tile tile;
			float area = width * depth;
			if (groups.TryGetValue(name, out tile))
			{
				tile.GroupArea += area;
				if (tile.Distance <= distance)
				{
					return;
				}
			}
			else
			{
				tile = new Tile { Name = name, GroupArea = area };
				groups[name] = tile;
			}
			tile.Distance = distance;
			tile.Renderer = renderer;
			tile.Center = bounds.center;
			tile.Top = bounds.max.y;
			tile.StepA = new Vector3(ux * width, 0f, uz * width);
			tile.StepB = new Vector3(-uz * depth, 0f, ux * depth);
		}

		private static void Prepare(Tile tile)
		{
			_tile = tile;
			_brightness = Main.Settings.CeilingBrightness;
			MeshRenderer renderer = tile.Renderer;
			MeshFilter filter = renderer.GetComponent<MeshFilter>();
			_mesh = filter == null ? null : filter.sharedMesh;
			_materials = renderer.sharedMaterials;
			_matrix = renderer.transform.localToWorldMatrix;
			_firstSubMesh = 0;
			if (renderer.isPartOfStaticBatch)
			{
				Transform root = BatchRoot == null ? null : BatchRoot.GetValue(renderer, null) as Transform;
				_matrix = root == null ? Matrix4x4.identity : root.localToWorldMatrix;
				_firstSubMesh = renderer.subMeshStartIndex;
			}
			_properties = new MaterialPropertyBlock[_materials.Length];
			for (int i = 0; i < _materials.Length; i++)
			{
				_properties[i] = new MaterialPropertyBlock();
				if (renderer.HasPropertyBlock())
				{
					renderer.GetPropertyBlock(_properties[i]);
				}
				foreach (string name in ColorNames)
				{
					if (_materials[i] != null && _materials[i].HasProperty(name))
					{
						Color color = _materials[i].GetColor(name);
						_properties[i].SetColor(name, new Color(color.r * _brightness, color.g * _brightness, color.b * _brightness, color.a));
					}
				}
			}
		}
	}

	/// Cuentas de las losas, sin Unity, para poder probarlas.
	public static class TileMath
	{
		/// Lados reales de un rectángulo girado, a partir de la caja recta que lo contiene.
		public static bool Solve(float ux, float uz, float boxX, float boxZ, out float width, out float depth)
		{
			float c = Math.Abs(ux), s = Math.Abs(uz);
			float det = c * c - s * s;
			width = 0f;
			depth = 0f;
			if (Math.Abs(det) < 0.15f)
			{
				return false; // casi 45°: no se puede saber
			}
			width = (boxX * c - boxZ * s) / det;
			depth = (boxZ * c - boxX * s) / det;
			return width > 0f && depth > 0f;
		}

		/// "Floor_A (12)" y "Floor_A" son la misma losa.
		public static string BaseName(string name)
		{
			int i = name.LastIndexOf(" (", StringComparison.Ordinal);
			return i > 0 && name.EndsWith(")", StringComparison.Ordinal) ? name.Substring(0, i) : name;
		}
	}
}
