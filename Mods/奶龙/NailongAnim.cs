using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace NailongTeacher;

/// <summary>
/// glTF 动画片段：解析 nailong.vrm 里的「立正」「走路」等 actions 并逐帧采样驱动骨骼。
/// 坐标转换与 GltfLoader 保持一致：translation=(-x,y,z)、quaternion=(x,-y,-z,w)。
/// </summary>
public sealed class NailongClip
{
    private struct Track
    {
        public int Node;

        public bool Rotation;

        public bool Scale;

        public float[] Times;

        public float[] Values;
    }

    public string Name = string.Empty;

    public float Duration = 0.1f;

    private readonly List<Track> tracks = new List<Track>();

    public void Sample(float time, Transform[] nodes)
    {
        float t = time % Duration;
        for (int i = 0; i < tracks.Count; i++)
        {
            Track track = tracks[i];
            Transform node = (track.Node >= 0 && track.Node < nodes.Length) ? nodes[track.Node] : null;
            if (node == null || track.Times == null || track.Times.Length == 0)
            {
                continue;
            }
            float[] times = track.Times;
            int last = times.Length - 1;
            int seg = 0;
            while (seg < last - 1 && times[seg + 1] <= t)
            {
                seg++;
            }
            int next = Math.Min(seg + 1, last);
            float span = times[next] - times[seg];
            float f = span > 1e-6f ? Mathf.Clamp01((t - times[seg]) / span) : 0f;
            if (track.Rotation)
            {
                Quaternion a = ReadQuat(track.Values, seg * 4);
                Quaternion b = ReadQuat(track.Values, next * 4);
                // 半球检查：两关键帧四元数符号相反时取反，避免插值走"远路"导致乱转
                if (Quaternion.Dot(a, b) < 0f)
                {
                    a = new Quaternion(-a.x, -a.y, -a.z, -a.w);
                }
                node.localRotation = Quaternion.Lerp(a, b, f);
            }
            else if (track.Scale)
            {
                // scale 是纯数值，不做坐标系镜像
                Vector3 a = ReadRawVec(track.Values, seg * 3);
                Vector3 b = ReadRawVec(track.Values, next * 3);
                node.localScale = Vector3.LerpUnclamped(a, b, f);
            }
            else
            {
                Vector3 a = ReadVec(track.Values, seg * 3);
                Vector3 b = ReadVec(track.Values, next * 3);
                node.localPosition = Vector3.LerpUnclamped(a, b, f);
            }
        }
    }

    private static Vector3 ReadVec(float[] values, int offset)
    {
        // glTF 右手 -> Unity 左手：x 取反（仅用于位置）
        return new Vector3(0f - values[offset], values[offset + 1], values[offset + 2]);
    }

    private static Vector3 ReadRawVec(float[] values, int offset)
    {
        // 原样读取（用于 scale 等纯数值通道）
        return new Vector3(values[offset], values[offset + 1], values[offset + 2]);
    }

    private static Quaternion ReadQuat(float[] values, int offset)
    {
        // glTF 四元数 (x,y,z,w) -> Unity (x,-y,-z,w)
        return new Quaternion(values[offset], 0f - values[offset + 1], 0f - values[offset + 2], values[offset + 3]);
    }

    /// <summary>解析 glb/gltf 文件中的全部 animations。</summary>
    public static List<NailongClip> LoadClips(string path)
    {
        var clips = new List<NailongClip>();
        byte[] bin = new byte[0];
        JObject doc;
        // vrm/glb 均为二进制 glTF 容器，走同一解析路径
        if (path.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".vrm", StringComparison.OrdinalIgnoreCase))
        {
            byte[] data = File.ReadAllBytes(path);
            int length = BitConverter.ToInt32(data, 8);
            int offset = 12;
            byte[] jsonBytes = null;
            while (offset < length)
            {
                int chunkLen = BitConverter.ToInt32(data, offset);
                int chunkType = BitConverter.ToInt32(data, offset + 4);
                if (chunkType == 0x4E4F534A)
                {
                    jsonBytes = new byte[chunkLen];
                    Buffer.BlockCopy(data, offset + 8, jsonBytes, 0, chunkLen);
                }
                else if (chunkType == 0x004E4942)
                {
                    bin = new byte[chunkLen];
                    Buffer.BlockCopy(data, offset + 8, bin, 0, chunkLen);
                }
                offset += 8 + chunkLen;
            }
            doc = JObject.Parse(System.Text.Encoding.UTF8.GetString(jsonBytes));
        }
        else
        {
            doc = JObject.Parse(File.ReadAllText(path));
            bin = File.ReadAllBytes(Path.ChangeExtension(path, ".bin"));
        }
        JToken animations = doc["animations"];
        if (animations == null)
        {
            return clips;
        }
        foreach (JToken animToken in animations)
        {
            JObject anim = (JObject)animToken;
            NailongClip clip = new NailongClip
            {
                Name = anim.Value<string>("name") ?? string.Empty
            };
            JToken samplers = anim["samplers"];
            foreach (JToken channelToken in anim["channels"])
            {
                JObject channel = (JObject)channelToken;
                int samplerIdx = channel.Value<int?>("sampler") ?? -1;
                JObject target = channel["target"] as JObject;
                JObject sampler = samplers[samplerIdx] as JObject;
                if (target == null || sampler == null || sampler["input"] == null || sampler["output"] == null)
                {
                    continue;
                }
                int node = target.Value<int?>("node") ?? -1;
                string pathProp = target.Value<string>("path") ?? string.Empty;
                float[] times = ReadAccessor(doc, bin, sampler.Value<int>("input"));
                float[] values = ReadAccessor(doc, bin, sampler.Value<int>("output"));
                if (times == null || values == null || times.Length == 0 || node < 0)
                {
                    continue;
                }
                Track track = new Track
                {
                    Node = node,
                    Times = times,
                    Values = values,
                    Rotation = pathProp == "rotation",
                    Scale = pathProp == "scale"
                };
                if (!track.Rotation && !track.Scale && pathProp != "translation")
                {
                    continue;
                }
                clip.tracks.Add(track);
                float end = times[times.Length - 1];
                if (end > clip.Duration)
                {
                    clip.Duration = end;
                }
            }
            if (clip.tracks.Count > 0 && clip.Duration > 0.01f)
            {
                clips.Add(clip);
            }
        }
        return clips;
    }

    private static float[] ReadAccessor(JObject doc, byte[] bin, int accessorIndex)
    {
        try
        {
            JToken accessor = doc["accessors"][accessorIndex];
            if (accessor == null || accessor.Value<int?>("componentType") != 5126)
            {
                return null;
            }
            string type = accessor.Value<string>("type");
            int comps = type == "SCALAR" ? 1 : type == "VEC3" ? 3 : type == "VEC4" ? 4 : 0;
            int bufferViewIdx = accessor.Value<int?>("bufferView") ?? -1;
            if (comps == 0 || bufferViewIdx < 0)
            {
                return null;
            }
            JObject bufferView = doc["bufferViews"][bufferViewIdx] as JObject;
            if (bufferView == null)
            {
                return null;
            }
            int start = bufferView.Value<int?>("byteOffset") ?? 0;
            start += accessor.Value<int?>("byteOffset") ?? 0;
            int count = accessor.Value<int>("count");
            int bytes = count * comps * 4;
            if (start < 0 || start + bytes > bin.Length)
            {
                return null;
            }
            float[] result = new float[count * comps];
            Buffer.BlockCopy(bin, start, result, 0, bytes);
            return result;
        }
        catch
        {
            return null;
        }
    }
}
