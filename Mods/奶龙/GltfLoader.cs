using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace NailongTeacher;

public static class GltfLoader
{
	public static Shader ShaderOverride;

	public static GltfModel Load(string path)
	{
		byte[] array = File.ReadAllBytes(path);
		if (array.Length < 20 || array[0] != 103 || array[1] != 108 || array[2] != 84 || array[3] != 70)
		{
			throw new InvalidDataException("不是有效的 GLB 文件：" + path);
		}
		int num = BitConverter.ToInt32(array, 12);
		JObject doc = JObject.Parse(Encoding.UTF8.GetString(array, 20, num));
		byte[] array2 = Array.Empty<byte>();
		int num2 = 20 + num;
		if (num2 + 8 <= array.Length)
		{
			int num3 = BitConverter.ToInt32(array, num2);
			if (num3 > 0 && num2 + 8 + num3 <= array.Length)
			{
				array2 = new byte[num3];
				Array.Copy(array, num2 + 8, array2, 0, num3);
			}
		}
		return Build(doc, array2);
	}

	private static GltfModel Build(JObject doc, byte[] bin)
	{
		//IL_002c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0032: Expected O, but got Unknown
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0066: Unknown result type (might be due to invalid IL or missing references)
		//IL_006d: Expected O, but got Unknown
		//IL_00a8: Unknown result type (might be due to invalid IL or missing references)
		//IL_031a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0321: Expected O, but got Unknown
		//IL_034e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0355: Expected O, but got Unknown
		//IL_0403: Unknown result type (might be due to invalid IL or missing references)
		//IL_040a: Expected O, but got Unknown
		//IL_059e: Unknown result type (might be due to invalid IL or missing references)
		//IL_05a3: Unknown result type (might be due to invalid IL or missing references)
		//IL_05b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_04fb: Unknown result type (might be due to invalid IL or missing references)
		//IL_0500: Unknown result type (might be due to invalid IL or missing references)
		//IL_046f: Unknown result type (might be due to invalid IL or missing references)
		GltfModel gltfModel = new GltfModel();
		JToken obj = doc["nodes"];
		JArray val = (JArray)(((object)((obj is JArray) ? obj : null)) ?? ((object)new JArray()));
		int count = ((JContainer)val).Count;
		GameObject val2 = new GameObject("NailongModel");
		gltfModel.Root = val2.transform;
		gltfModel.Nodes = (Transform[])(object)new Transform[count];
		gltfModel.NodeNames = new string[count];
		for (int i = 0; i < count; i++)
		{
			JObject val3 = (JObject)val[i];
			string text = ((JToken)val3).Value<string>((object)"name") ?? ("node" + i);
			Transform transform = new GameObject("n" + i + "_" + text).transform;
			transform.SetParent(gltfModel.Root, false);
			ApplyNodeTransform(transform, val3);
			gltfModel.Nodes[i] = transform;
			gltfModel.NodeNames[i] = text;
		}
		for (int j = 0; j < count; j++)
		{
			JToken obj2 = val[j][(object)"children"];
			JArray val4 = (JArray)(object)((obj2 is JArray) ? obj2 : null);
			if (val4 == null)
			{
				continue;
			}
			foreach (JToken item in val4)
			{
				int num = (int)item;
				gltfModel.Nodes[num].SetParent(gltfModel.Nodes[j], false);
			}
		}
		Dictionary<int, Material> dictionary = new Dictionary<int, Material>();
		JToken obj3 = doc["materials"];
		JArray val5 = (JArray)(object)((obj3 is JArray) ? obj3 : null);
		Texture2D[] array = (Texture2D[])(object)new Texture2D[0];
		JToken obj4 = doc["images"];
		JArray val6 = (JArray)(object)((obj4 is JArray) ? obj4 : null);
		JToken obj5 = doc["textures"];
		JArray val7 = (JArray)(object)((obj5 is JArray) ? obj5 : null);
		Texture2D[] array2 = (Texture2D[])(object)new Texture2D[(val6 != null) ? ((JContainer)val6).Count : 0];
		if (val7 != null)
		{
			array = (Texture2D[])(object)new Texture2D[((JContainer)val7).Count];
			for (int k = 0; k < ((JContainer)val7).Count; k++)
			{
				JToken obj6 = val7[k];
				JObject val8 = (JObject)(object)((obj6 is JObject) ? obj6 : null);
				if (val8 == null || val8["source"] == null)
				{
					continue;
				}
				int num2 = (int)val8["source"];
				if (num2 >= 0 && num2 < array2.Length)
				{
					if (array2[num2] == null)
					{
						ref Texture2D reference = ref array2[num2];
						JToken obj7 = val6[num2];
						reference = LoadImage(doc, bin, (JObject)(object)((obj7 is JObject) ? obj7 : null));
					}
					array[k] = array2[num2];
					if (array[k] != null)
					{
						gltfModel.Textures.Add(array[k]);
					}
				}
			}
		}
		else if (val6 != null)
		{
			array = (Texture2D[])(object)new Texture2D[((JContainer)val6).Count];
			for (int l = 0; l < ((JContainer)val6).Count; l++)
			{
				ref Texture2D reference2 = ref array[l];
				JToken obj8 = val6[l];
				reference2 = LoadImage(doc, bin, (JObject)(object)((obj8 is JObject) ? obj8 : null));
				if (array[l] != null)
				{
					gltfModel.Textures.Add(array[l]);
				}
			}
		}
		JToken obj9 = doc["skins"];
		JArray val9 = (JArray)(object)((obj9 is JArray) ? obj9 : null);
		JToken obj10 = doc["meshes"];
		JArray val10 = (JArray)(object)((obj10 is JArray) ? obj10 : null);
		if (val10 == null)
		{
			return gltfModel;
		}
		for (int m = 0; m < count; m++)
		{
			JObject val11 = (JObject)val[m];
			if (val11["mesh"] == null)
			{
				continue;
			}
			int num3 = (int)val11["mesh"];
			JObject val12 = (JObject)val10[num3];
			bool flag = val11["skin"] != null;
			Transform[] array3 = null;
			if (flag)
			{
				int num4 = (int)val11["skin"];
				JToken obj11 = val9[num4][(object)"joints"];
				JArray val13 = (JArray)(object)((obj11 is JArray) ? obj11 : null);
				array3 = (Transform[])(object)new Transform[((JContainer)val13).Count];
				for (int n = 0; n < ((JContainer)val13).Count; n++)
				{
					array3[n] = gltfModel.Nodes[(int)val13[n]];
				}
			}
			JToken obj12 = val12["primitives"];
			JArray val14 = (JArray)(object)((obj12 is JArray) ? obj12 : null);
			if (val14 == null)
			{
				continue;
			}
			for (int num5 = 0; num5 < ((JContainer)val14).Count; num5++)
			{
				JObject val15 = (JObject)val14[num5];
				Mesh val16 = BuildPrimitive(doc, bin, val15, gltfModel);
				if (val16 == null)
				{
					continue;
				}
				Material value = null;
				if (val15["material"] != null)
				{
					int num6 = (int)val15["material"];
					if (!dictionary.TryGetValue(num6, out value))
					{
						value = (dictionary[num6] = BuildMaterial((val5 == null || num6 >= ((JContainer)val5).Count) ? ((JObject)null) : ((JObject)val5[num6]), array));
						if (value != null)
						{
							gltfModel.Materials.Add(value);
						}
					}
				}
				if (value == null)
				{
					value = BuildMaterial(null, array);
					if (value != null)
					{
						gltfModel.Materials.Add(value);
					}
				}
				gltfModel.Meshes.Add(val16);
				if (flag)
				{
					GameObject val18 = new GameObject("n" + m + "_skin" + num5);
					val18.transform.SetParent(gltfModel.Root, false);
					SkinnedMeshRenderer val19 = val18.AddComponent<SkinnedMeshRenderer>();
					val19.sharedMesh = val16;
					val19.bones = array3;
					val19.rootBone = ((array3.Length != 0) ? array3[0] : gltfModel.Root);
					((Renderer)val19).sharedMaterial = value;
					val19.updateWhenOffscreen = true;
					((Renderer)val19).shadowCastingMode = (ShadowCastingMode)1;
					((Renderer)val19).receiveShadows = true;
					val16.bindposes = BuildBindposes(array3);
					gltfModel.Renderers.Add(val19);
				}
				else
				{
					GameObject val20 = new GameObject("n" + m + "_static" + num5);
					val20.transform.SetParent(gltfModel.Nodes[m], false);
					MeshFilter val21 = val20.AddComponent<MeshFilter>();
					MeshRenderer obj13 = val20.AddComponent<MeshRenderer>();
					val21.sharedMesh = val16;
					((Renderer)obj13).sharedMaterial = value;
					((Renderer)obj13).shadowCastingMode = (ShadowCastingMode)1;
					((Renderer)obj13).receiveShadows = true;
				}
			}
		}
		ReadHumanoid(doc, gltfModel);
		return gltfModel;
	}

	private static Matrix4x4[] BuildBindposes(Transform[] joints)
	{
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		Matrix4x4[] array = (Matrix4x4[])(object)new Matrix4x4[joints.Length];
		for (int i = 0; i < joints.Length; i++)
		{
			array[i] = ((joints[i] != null) ? joints[i].worldToLocalMatrix : Matrix4x4.identity);
		}
		return array;
	}

	private static void ReadHumanoid(JObject doc, GltfModel model)
	{
		JToken obj = doc["extensions"];
		JObject val = (JObject)(object)((obj is JObject) ? obj : null);
		if (val == null)
		{
			return;
		}
		JToken obj2 = val["VRMC_vrm"];
		JObject val2 = (JObject)(object)((obj2 is JObject) ? obj2 : null);
		if (val2 != null)
		{
			JToken obj3 = val2["humanoid"];
			JToken obj4 = ((obj3 != null) ? obj3[(object)"humanBones"] : null);
			JObject val3 = (JObject)(object)((obj4 is JObject) ? obj4 : null);
			if (val3 != null)
			{
				foreach (JProperty item in val3.Properties())
				{
					JToken value = item.Value;
					JObject val4 = (JObject)(object)((value is JObject) ? value : null);
					if (val4 != null && val4["node"] != null)
					{
						model.HumanBones[item.Name] = (int)val4["node"];
					}
				}
			}
			model.HeadNode = ReadBoneNode(model, "head");
			model.HipsNode = ReadBoneNode(model, "hips");
			return;
		}
		JToken obj5 = val["VRM"];
		JObject val5 = (JObject)(object)((obj5 is JObject) ? obj5 : null);
		if (val5 == null)
		{
			return;
		}
		JToken obj6 = val5["humanoid"];
		JToken obj7 = ((obj6 != null) ? obj6[(object)"humanBones"] : null);
		JArray val6 = (JArray)(object)((obj7 is JArray) ? obj7 : null);
		if (val6 != null)
		{
			foreach (JToken item2 in val6)
			{
				string text = item2.Value<string>((object)"bone");
				if (!string.IsNullOrEmpty(text) && item2[(object)"node"] != null)
				{
					model.HumanBones[text] = (int)item2[(object)"node"];
				}
			}
		}
		model.HeadNode = ReadBoneNode(model, "head");
		model.HipsNode = ReadBoneNode(model, "hips");
	}

	private static int ReadBoneNode(GltfModel model, string name)
	{
		if (!model.HumanBones.TryGetValue(name, out var value))
		{
			return -1;
		}
		return value;
	}

	private static void ApplyNodeTransform(Transform tr, JObject node)
	{
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_023b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0250: Unknown result type (might be due to invalid IL or missing references)
		//IL_0261: Unknown result type (might be due to invalid IL or missing references)
		//IL_007a: Unknown result type (might be due to invalid IL or missing references)
		//IL_009e: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ac: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ae: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ba: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00db: Unknown result type (might be due to invalid IL or missing references)
		//IL_00de: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ee: Unknown result type (might be due to invalid IL or missing references)
		JToken obj = node["matrix"];
		JArray val = (JArray)(object)((obj is JArray) ? obj : null);
		if (val != null && ((JContainer)val).Count == 16)
		{
			Matrix4x4 val2 = Matrix4x4.identity;
			for (int i = 0; i < 4; i++)
			{
				val2.SetColumn(i, new Vector4((float)val[i * 4], (float)val[i * 4 + 1], (float)val[i * 4 + 2], (float)val[i * 4 + 3]));
			}
			Matrix4x4 val3 = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
			val2 = val3 * val2 * val3;
			Vector3 localPosition = (Vector4)val2.GetColumn(3);
			Vector3 lossyScale = val2.lossyScale;
			Quaternion rotation = val2.rotation;
			tr.localPosition = localPosition;
			tr.localRotation = rotation;
			tr.localScale = lossyScale;
			return;
		}
		float num = 0f;
		float num2 = 0f;
		float num3 = 0f;
		float num4 = 0f;
		float num5 = 0f;
		float num6 = 0f;
		float num7 = 1f;
		float num8 = 1f;
		float num9 = 1f;
		float num10 = 1f;
		JToken obj2 = node["translation"];
		JArray val4 = (JArray)(object)((obj2 is JArray) ? obj2 : null);
		if (val4 != null && ((JContainer)val4).Count == 3)
		{
			num = (float)val4[0];
			num2 = (float)val4[1];
			num3 = (float)val4[2];
		}
		JToken obj3 = node["rotation"];
		JArray val5 = (JArray)(object)((obj3 is JArray) ? obj3 : null);
		if (val5 != null && ((JContainer)val5).Count == 4)
		{
			num4 = (float)val5[0];
			num5 = (float)val5[1];
			num6 = (float)val5[2];
			num7 = (float)val5[3];
		}
		JToken obj4 = node["scale"];
		JArray val6 = (JArray)(object)((obj4 is JArray) ? obj4 : null);
		if (val6 != null && ((JContainer)val6).Count == 3)
		{
			num8 = (float)val6[0];
			num9 = (float)val6[1];
			num10 = (float)val6[2];
		}
		tr.localPosition = new Vector3(0f - num, num2, num3);
		tr.localRotation = new Quaternion(num4, 0f - num5, 0f - num6, num7);
		tr.localScale = new Vector3(num8, num9, num10);
	}

	private static Texture2D LoadImage(JObject doc, byte[] bin, JObject image)
	{
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Expected O, but got Unknown
		//IL_0097: Unknown result type (might be due to invalid IL or missing references)
		//IL_009e: Expected O, but got Unknown
		if (image == null || image["bufferView"] == null)
		{
			return null;
		}
		JObject val = (JObject)((JArray)doc["bufferViews"])[(int)image["bufferView"]];
		int num = ((val["byteOffset"] != null) ? ((int)val["byteOffset"]) : 0);
		int num2 = (int)val["byteLength"];
		if (num < 0 || num2 <= 0 || num + num2 > bin.Length)
		{
			return null;
		}
		byte[] array = new byte[num2];
		Array.Copy(bin, num, array, 0, num2);
		Texture2D val2 = new Texture2D(2, 2, (TextureFormat)4, false, false);
		if (!ImageConversion.LoadImage(val2, array, true))
		{
			UnityEngine.Object.Destroy(val2);
			return null;
		}
		val2.name = ((JToken)image).Value<string>((object)"name") ?? "image";
		((Texture)val2).wrapMode = (TextureWrapMode)0;
		((Texture)val2).filterMode = (FilterMode)1;
		return val2;
	}

	private static Material BuildMaterial(JObject def, Texture2D[] textures)
	{
		//IL_0043: Unknown result type (might be due to invalid IL or missing references)
		//IL_0049: Expected O, but got Unknown
		//IL_0071: Unknown result type (might be due to invalid IL or missing references)
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0265: Unknown result type (might be due to invalid IL or missing references)
		Shader val = Shader.Find("Universal Render Pipeline/Unlit");
		if (val == null)
		{
			val = Shader.Find("Universal Render Pipeline/Lit");
		}
		if (val == null)
		{
			val = ShaderOverride;
		}
		if (val == null)
		{
			val = Shader.Find("Unlit/Texture");
		}
		Material val2 = new Material(val);
		string text = ((def != null) ? ((JToken)def).Value<string>((object)"name") : null);
		val2.name = (string.IsNullOrEmpty(text) ? "NailongMaterial" : text);
		Color white = Color.white;
		Texture2D val3 = null;
		string text2 = "OPAQUE";
		bool flag = false;
		if (def != null)
		{
			JToken obj = def["pbrMetallicRoughness"];
			JObject val4 = (JObject)(object)((obj is JObject) ? obj : null);
			if (val4 != null)
			{
				JToken obj2 = val4["baseColorFactor"];
				JArray val5 = (JArray)(object)((obj2 is JArray) ? obj2 : null);
				if (val5 != null && ((JContainer)val5).Count >= 4)
				{
					white = new Color((float)val5[0], (float)val5[1], (float)val5[2], (float)val5[3]);
				}
				JToken obj3 = val4["baseColorTexture"];
				JObject val6 = (JObject)(object)((obj3 is JObject) ? obj3 : null);
				if (val6 != null && doc_has(textures, (int)val6["index"]))
				{
					val3 = textures[(int)val6["index"]];
				}
			}
			text2 = ((JToken)def).Value<string>((object)"alphaMode") ?? "OPAQUE";
			flag = ((JToken)def).Value<bool>((object)"doubleSided");
		}
		if (val2.HasProperty("_BaseMap"))
		{
			val2.SetTexture("_BaseMap", (Texture)(object)val3);
		}
		else if (val2.HasProperty("_MainTex"))
		{
			val2.SetTexture("_MainTex", (Texture)(object)val3);
		}
		if (val2.HasProperty("_BaseColor"))
		{
			val2.SetColor("_BaseColor", white);
		}
		if (val2.HasProperty("_Color"))
		{
			val2.SetColor("_Color", white);
		}
		if (val2.HasProperty("_Smoothness"))
		{
			val2.SetFloat("_Smoothness", 0.1f);
		}
		if (val2.HasProperty("_Metallic"))
		{
			val2.SetFloat("_Metallic", 0f);
		}
		if (val2.HasProperty("_Cull"))
		{
			val2.SetFloat("_Cull", flag ? 0f : 2f);
		}
		if (val2.HasProperty("_Cutoff"))
		{
			val2.SetFloat("_Cutoff", 0.5f);
		}
		if (val2.HasProperty("_EmissionColor"))
		{
			val2.SetColor("_EmissionColor", Color.black);
			val2.DisableKeyword("_EMISSION");
		}
		if (text2 == "BLEND" && val2.HasProperty("_Surface"))
		{
			val2.SetFloat("_Surface", 1f);
			val2.SetFloat("_Blend", 0f);
			val2.SetFloat("_SrcBlend", 5f);
			val2.SetFloat("_DstBlend", 10f);
			val2.SetFloat("_ZWrite", 0f);
			val2.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			val2.DisableKeyword("_ALPHATEST_ON");
			val2.SetFloat("_AlphaClip", 0f);
			val2.renderQueue = 3000;
		}
		else if (text2 == "MASK" && val2.HasProperty("_AlphaClip"))
		{
			val2.EnableKeyword("_ALPHATEST_ON");
			val2.SetFloat("_AlphaClip", 1f);
		}
		return val2;
	}

	private static bool doc_has(Texture2D[] textures, int index)
	{
		if (textures != null && index >= 0 && index < textures.Length)
		{
			return textures[index] != null;
		}
		return false;
	}

	private static Mesh BuildPrimitive(JObject doc, byte[] bin, JObject prim, GltfModel model)
	{
		//IL_006c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0071: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00de: Unknown result type (might be due to invalid IL or missing references)
		//IL_013b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0140: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cc: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d3: Expected O, but got Unknown
		//IL_0275: Unknown result type (might be due to invalid IL or missing references)
		//IL_038f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0391: Unknown result type (might be due to invalid IL or missing references)
		JToken obj = prim["attributes"];
		JObject val = (JObject)(object)((obj is JObject) ? obj : null);
		if (val == null || val["POSITION"] == null)
		{
			return null;
		}
		float[] array = ReadFloats(doc, bin, (int)val["POSITION"]);
		int num = array.Length / 3;
		if (num == 0)
		{
			return null;
		}
		Vector3[] array2 = (Vector3[])(object)new Vector3[num];
		for (int i = 0; i < num; i++)
		{
			array2[i] = new Vector3(0f - array[i * 3], array[i * 3 + 1], array[i * 3 + 2]);
		}
		Vector3[] array3 = (Vector3[])(object)new Vector3[num];
		bool flag = val["NORMAL"] != null;
		if (flag)
		{
			float[] array4 = ReadFloats(doc, bin, (int)val["NORMAL"]);
			for (int j = 0; j < num; j++)
			{
				array3[j] = new Vector3(0f - array4[j * 3], array4[j * 3 + 1], array4[j * 3 + 2]);
			}
		}
		Vector2[] array5 = (Vector2[])(object)new Vector2[num];
		if (val["TEXCOORD_0"] != null)
		{
			float[] array6 = ReadFloats(doc, bin, (int)val["TEXCOORD_0"]);
			for (int k = 0; k < num; k++)
			{
				array5[k] = new Vector2(array6[k * 2], 1f - array6[k * 2 + 1]);
			}
		}
		int[] array7;
		if (prim["indices"] != null)
		{
			array7 = ReadIndices(doc, bin, (int)prim["indices"]);
		}
		else
		{
			array7 = new int[num];
			for (int l = 0; l < num; l++)
			{
				array7[l] = l;
			}
		}
		for (int m = 0; m + 2 < array7.Length; m += 3)
		{
			int num2 = array7[m + 1];
			array7[m + 1] = array7[m + 2];
			array7[m + 2] = num2;
		}
		Mesh val2 = new Mesh();
		val2.name = "NailongMesh";
		if (num > 65535)
		{
			val2.indexFormat = (IndexFormat)1;
		}
		val2.SetVertices(array2);
		if (flag)
		{
			val2.SetNormals(array3);
		}
		val2.SetUVs(0, array5);
		BoneWeight[] array8 = null;
		if (val["JOINTS_0"] != null && val["WEIGHTS_0"] != null)
		{
			int[] array9 = ReadIndices(doc, bin, (int)val["JOINTS_0"]);
			float[] array10 = ReadFloats(doc, bin, (int)val["WEIGHTS_0"]);
			array8 = (BoneWeight[])(object)new BoneWeight[num];
			for (int n = 0; n < num; n++)
			{
				BoneWeight val3 = default(BoneWeight);
				val3.boneIndex0 = array9[n * 4];
				val3.boneIndex1 = array9[n * 4 + 1];
				val3.boneIndex2 = array9[n * 4 + 2];
				val3.boneIndex3 = array9[n * 4 + 3];
				val3.weight0 = array10[n * 4];
				val3.weight1 = array10[n * 4 + 1];
				val3.weight2 = array10[n * 4 + 2];
				val3.weight3 = array10[n * 4 + 3];
				float num3 = val3.weight0 + val3.weight1 + val3.weight2 + val3.weight3;
				if (num3 <= 0.0001f)
				{
					val3.boneIndex0 = 0;
					val3.weight0 = 1f;
				}
				else if (Mathf.Abs(num3 - 1f) > 0.001f)
				{
					val3.weight0 = val3.weight0 / num3;
					val3.weight1 = val3.weight1 / num3;
					val3.weight2 = val3.weight2 / num3;
					val3.weight3 = val3.weight3 / num3;
				}
				array8[n] = val3;
			}
			val2.boneWeights = array8;
		}
		val2.SetTriangles(array7, 0);
		if (!flag)
		{
			val2.RecalculateNormals();
		}
		val2.RecalculateBounds();
		return val2;
	}

	private static JObject Accessor(JObject doc, int index)
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Expected O, but got Unknown
		return (JObject)((JArray)doc["accessors"])[index];
	}

	private static JObject View(JObject doc, int index)
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Expected O, but got Unknown
		return (JObject)((JArray)doc["bufferViews"])[index];
	}

	private static int ComponentSize(int componentType)
	{
		switch (componentType)
		{
		case 5120:
		case 5121:
			return 1;
		case 5122:
		case 5123:
			return 2;
		case 5125:
		case 5126:
			return 4;
		default:
			return 1;
		}
	}

	private static int ComponentCount(string type)
	{
		return type switch
		{
			"SCALAR" => 1, 
			"VEC2" => 2, 
			"VEC3" => 3, 
			"VEC4" => 4, 
			"MAT2" => 4, 
			"MAT3" => 9, 
			"MAT4" => 16, 
			_ => 1, 
		};
	}

	private static float ReadComponent(byte[] bin, int offset, int componentType, bool normalized)
	{
		switch (componentType)
		{
		case 5120:
		{
			sbyte b2 = (sbyte)bin[offset];
			if (!normalized)
			{
				return b2;
			}
			return Mathf.Max((float)b2 / 127f, -1f);
		}
		case 5121:
		{
			byte b = bin[offset];
			if (!normalized)
			{
				return (int)b;
			}
			return (float)(int)b / 255f;
		}
		case 5122:
		{
			short num2 = BitConverter.ToInt16(bin, offset);
			if (!normalized)
			{
				return num2;
			}
			return Mathf.Max((float)num2 / 32767f, -1f);
		}
		case 5123:
		{
			ushort num = BitConverter.ToUInt16(bin, offset);
			if (!normalized)
			{
				return (int)num;
			}
			return (float)(int)num / 65535f;
		}
		case 5125:
			return BitConverter.ToUInt32(bin, offset);
		case 5126:
			return BitConverter.ToSingle(bin, offset);
		default:
			return 0f;
		}
	}

	private static int[] ReadIndices(JObject doc, byte[] bin, int accessorIndex)
	{
		JObject val = Accessor(doc, accessorIndex);
		int num = (int)val["count"];
		int componentType = (int)val["componentType"];
		int num2 = ComponentCount(((JToken)val).Value<string>((object)"type") ?? "SCALAR");
		int num3 = ComponentSize(componentType);
		int num4 = num2 * num3;
		int num5 = ((val["bufferView"] != null) ? ((int)val["bufferView"]) : (-1));
		if (num5 < 0)
		{
			return new int[num * num2];
		}
		JObject val2 = View(doc, num5);
		int num6 = ((val2["byteOffset"] != null) ? ((int)val2["byteOffset"]) : 0) + ((val["byteOffset"] != null) ? ((int)val["byteOffset"]) : 0);
		int num7 = ((val2["byteStride"] != null) ? ((int)val2["byteStride"]) : 0);
		if (num7 > 0)
		{
			num4 = num7;
		}
		bool normalized = val["normalized"] != null && (bool)val["normalized"];
		int num8 = num * num2;
		int[] array = new int[num8];
		for (int i = 0; i < num8; i++)
		{
			int num9 = i / num2;
			int num10 = i % num2;
			int offset = num6 + num9 * num4 + num10 * num3;
			array[i] = (int)ReadComponent(bin, offset, componentType, normalized);
		}
		return array;
	}

	private static float[] ReadFloats(JObject doc, byte[] bin, int accessorIndex)
	{
		JObject val = Accessor(doc, accessorIndex);
		int num = (int)val["count"];
		int componentType = (int)val["componentType"];
		int num2 = ComponentCount(((JToken)val).Value<string>((object)"type") ?? "SCALAR");
		int num3 = ComponentSize(componentType);
		int num4 = num2 * num3;
		int num5 = ((val["bufferView"] != null) ? ((int)val["bufferView"]) : (-1));
		if (num5 < 0)
		{
			return new float[num * num2];
		}
		JObject val2 = View(doc, num5);
		int num6 = ((val2["byteOffset"] != null) ? ((int)val2["byteOffset"]) : 0) + ((val["byteOffset"] != null) ? ((int)val["byteOffset"]) : 0);
		int num7 = ((val2["byteStride"] != null) ? ((int)val2["byteStride"]) : 0);
		if (num7 > 0)
		{
			num4 = num7;
		}
		bool normalized = val["normalized"] != null && (bool)val["normalized"];
		int num8 = num * num2;
		float[] array = new float[num8];
		for (int i = 0; i < num8; i++)
		{
			int num9 = i / num2;
			int num10 = i % num2;
			int offset = num6 + num9 * num4 + num10 * num3;
			array[i] = ReadComponent(bin, offset, componentType, normalized);
		}
		return array;
	}
}
