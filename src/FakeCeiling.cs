using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace RoguePadCam
{
	/// Techo inventado: dibuja el suelo de la sala reflejado a la altura de las paredes.
	/// No crea objetos ni toca los del juego; solo se dibuja mientras la tercera persona está activa.
	public static class FakeCeiling
	{
		private const float Radius = 45f;
		private const float RescanDistance = 12f;
		private const float RescanTime = 3f;
		private const int MaxPieces = 250;
		private const int LastOpaqueQueue = 2500;

		private struct Piece
		{
			public MeshRenderer Renderer;
			public Mesh Mesh;
			public Material[] Materials;
			public int FirstSubMesh;
			public Matrix4x4 Matrix;
			public int Layer;
			public MaterialPropertyBlock Properties;
			public float Distance;
		}

		// En lotes estáticos los vértices van respecto a la raíz del lote, no al objeto.
		private static readonly PropertyInfo BatchRoot =
			typeof(Renderer).GetProperty("staticBatchRootTransform", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

		private static readonly List<Piece> Pieces = new List<Piece>();
		private static Vector3 _scanPosition;
		private static float _scanTime = -100f;
		private static bool _scanned;
		private static float _autoHeight;

		public static string Status
		{
			get
			{
				if (!Main.Settings.FakeCeiling)
				{
					return "No";
				}
				return _scanned ? Texts.T("Yes", "Sí") + " (" + Pieces.Count + Texts.T(" pieces, ", " piezas, ") + Height.ToString("0") + " m)" : Texts.T("Yes", "Sí");
			}
		}

		private static float Height
		{
			get { return Main.Settings.CeilingHeight > 0f ? Main.Settings.CeilingHeight : _autoHeight; }
		}

		public static void Forget()
		{
			Pieces.Clear();
			_scanned = false;
			_scanTime = -100f;
		}

		public static void Draw(Vector3 character, Vector3 camera)
		{
			if (!Main.Settings.FakeCeiling)
			{
				return;
			}
			float elapsed = Time.realtimeSinceStartup - _scanTime;
			bool moved = (character - _scanPosition).magnitude > RescanDistance || Mathf.Abs(character.y - _scanPosition.y) > 2f;
			if (!_scanned || (moved && elapsed > RescanTime))
			{
				Scan(character);
			}
			float ceiling = _scanPosition.y + Height;
			if (camera.y > ceiling - 0.3f)
			{
				return; // vista desde encima: taparía la sala
			}
			Matrix4x4 mirror = Matrix4x4.identity;
			mirror.m11 = -1f;
			mirror.m13 = _scanPosition.y + ceiling;
			foreach (Piece piece in Pieces)
			{
				if (piece.Renderer == null || piece.Mesh == null)
				{
					Forget(); // la zona ha cambiado
					return;
				}
				Matrix4x4 matrix = mirror * piece.Matrix;
				for (int i = 0; i < piece.Materials.Length; i++)
				{
					int subMesh = piece.FirstSubMesh + i;
					if (piece.Materials[i] != null && subMesh < piece.Mesh.subMeshCount)
					{
						Graphics.DrawMesh(piece.Mesh, matrix, piece.Materials[i], piece.Layer, null, subMesh, piece.Properties, false, true, true);
					}
				}
			}
		}

		private static void Scan(Vector3 character)
		{
			_scanned = true;
			_scanTime = Time.realtimeSinceStartup;
			_scanPosition = character;
			Pieces.Clear();
			List<float> tops = new List<float>();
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
				if (distance > Radius)
				{
					continue;
				}
				// Paredes: nacen cerca del suelo y suben. Dan la altura del techo.
				if (distance < 25f && bounds.size.y > 3f && bounds.min.y < character.y + 2f && top > 4f && top < 40f)
				{
					tops.Add(top);
				}
				bool floor = top > -1.5f && top < 1f && bounds.size.y < 4f && Mathf.Max(bounds.size.x, bounds.size.z) > 2f
					&& Mathf.Min(bounds.size.x, bounds.size.z) > 1f;
				if (floor)
				{
					AddPiece(renderer, distance);
				}
			}
			tops.Sort();
			_autoHeight = tops.Count == 0 ? 8f : Mathf.Clamp(tops[(int)((tops.Count - 1) * 0.75f)], 5f, 20f);
			if (Pieces.Count > MaxPieces)
			{
				Pieces.Sort((a, b) => a.Distance.CompareTo(b.Distance));
				Pieces.RemoveRange(MaxPieces, Pieces.Count - MaxPieces);
			}
		}

		private static void AddPiece(MeshRenderer renderer, float distance)
		{
			MeshFilter filter = renderer.GetComponent<MeshFilter>();
			Mesh mesh = filter == null ? null : filter.sharedMesh;
			Material[] materials = renderer.sharedMaterials;
			if (mesh == null || materials.Length == 0 || materials[0] == null || materials[0].renderQueue > LastOpaqueQueue)
			{
				return;
			}
			Matrix4x4 matrix = renderer.localToWorldMatrix;
			int first = 0;
			if (renderer.isPartOfStaticBatch)
			{
				Transform root = BatchRoot == null ? null : BatchRoot.GetValue(renderer, null) as Transform;
				matrix = root == null ? Matrix4x4.identity : root.localToWorldMatrix;
				first = renderer.subMeshStartIndex;
			}
			MaterialPropertyBlock properties = null;
			if (renderer.HasPropertyBlock())
			{
				properties = new MaterialPropertyBlock();
				renderer.GetPropertyBlock(properties);
			}
			Pieces.Add(new Piece
			{
				Renderer = renderer,
				Mesh = mesh,
				Materials = materials,
				FirstSubMesh = first,
				Matrix = matrix,
				Layer = renderer.gameObject.layer,
				Properties = properties,
				Distance = distance
			});
		}
	}
}
