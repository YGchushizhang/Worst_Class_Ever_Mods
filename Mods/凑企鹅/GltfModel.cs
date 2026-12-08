using System.Collections.Generic;
using UnityEngine;

namespace PenguinStudent;

public sealed class GltfModel
{
	public Transform Root;

	public Transform[] Nodes;

	public string[] NodeNames;

	public readonly List<SkinnedMeshRenderer> Renderers = new List<SkinnedMeshRenderer>();

	public readonly List<Mesh> Meshes = new List<Mesh>();

	public readonly List<Material> Materials = new List<Material>();

	public readonly List<Texture2D> Textures = new List<Texture2D>();

	public readonly Dictionary<string, int> HumanBones = new Dictionary<string, int>();

	public int HeadNode = -1;

	public int HipsNode = -1;

	public float RestHeight
	{
		get
		{
			//IL_0025: Unknown result type (might be due to invalid IL or missing references)
			//IL_0037: Unknown result type (might be due to invalid IL or missing references)
			//IL_003c: Unknown result type (might be due to invalid IL or missing references)
			//IL_0041: Unknown result type (might be due to invalid IL or missing references)
			if (HeadNode < 0 || HipsNode < 0)
			{
				return 1f;
			}
			Vector3 val = Nodes[HeadNode].position - Nodes[HipsNode].position;
			float magnitude = val.magnitude;
			if (!(magnitude > 0.01f))
			{
				return 1f;
			}
			return magnitude;
		}
	}

	public Transform Bone(string humanoidBone)
	{
		if (humanoidBone != null && HumanBones.TryGetValue(humanoidBone, out var value) && value >= 0 && value < Nodes.Length)
		{
			return Nodes[value];
		}
		return null;
	}

	public Transform FindNode(string name)
	{
		if (NodeNames == null)
		{
			return null;
		}
		for (int i = 0; i < NodeNames.Length; i++)
		{
			if (NodeNames[i] == name && Nodes[i] != null)
			{
				return Nodes[i];
			}
		}
		return null;
	}
}
