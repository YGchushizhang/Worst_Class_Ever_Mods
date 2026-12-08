using UnityEngine;
using UnityEngine.Rendering;

namespace LiangWufeng
{
    /// <summary>
    /// 本地玩家做俯卧撑时，在渲染前把主相机压向地面：
    /// 相机高度随俯卧撑节奏上下移动（靠近/远离地面），同时强制低头，鼠标无法抬头。
    /// </summary>
    public sealed class WuFengCameraEffect : MonoBehaviour
    {
        /// <summary>是否正在俯卧撑（由 WuFengBehaviour 每帧更新）。</summary>
        public static bool Active;

        /// <summary>俯卧撑动作相位 0~1，一秒一个循环。</summary>
        public static float Phase01;

        /// <summary>本地玩家脚下的地面高度，用于避免相机穿到地板下面。</summary>
        public static float GroundY;

        private const float BasePitch = 52f;
        /// <summary>相对正常第三人称相机高度下沉的基础距离。</summary>
        private const float HeightDown = 1f;
        /// <summary>上下移动幅度（靠近/远离地面）。</summary>
        private const float HeightAmplitude = 0.3f;
        private const float MinHeightAboveGround = 0.25f;

        private Camera targetCamera;
        private float blend;

        private static float s_shakeAmplitude;
        private static float s_shakeDuration = 0.01f;
        private static float s_shakeElapsed = 0.01f;

        /// <summary>发射杀鲸霸拳时的轻微屏幕震动。</summary>
        public static void Shake(float amplitude, float duration)
        {
            s_shakeAmplitude = Mathf.Max(0f, amplitude);
            s_shakeDuration = Mathf.Max(0.01f, duration);
            s_shakeElapsed = 0f;
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == null || camera.cameraType != CameraType.Game || camera != GetTargetCamera())
            {
                return;
            }

            // 进出俯卧撑时平滑过渡，避免相机瞬移
            blend = Mathf.MoveTowards(blend, Active ? 1f : 0f, Time.deltaTime * 5f);
            bool exercising = blend > 0.0001f;
            bool shaking = s_shakeElapsed < s_shakeDuration;
            if (!exercising && !shaking)
            {
                return;
            }

            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            if (exercising)
            {
                Vector3 forward = camera.transform.forward;
                float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                float naturalPitch = Mathf.Asin(Mathf.Clamp(-forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                float pitch = Mathf.Lerp(naturalPitch, BasePitch, blend);

                // 一秒一个俯卧撑循环：身体下去时相机靠近地面，撑起时远离地面
                float down = HeightDown + HeightAmplitude * Mathf.Sin(Phase01 * Mathf.PI * 2f);
                float floorLimit = GroundY + MinHeightAboveGround;
                position.y = Mathf.Max(floorLimit, position.y - down * blend);
                rotation = Quaternion.Euler(pitch, yaw, 0f);
            }
            if (shaking)
            {
                s_shakeElapsed += Time.deltaTime;
                float remain = 1f - Mathf.Clamp01(s_shakeElapsed / s_shakeDuration);
                float amp = s_shakeAmplitude * remain * remain;
                float t = Time.time;
                position += camera.transform.right * (Mathf.Sin(t * 63f) * amp)
                    + camera.transform.up * (Mathf.Sin(t * 81f + 1.3f) * amp * 0.6f);
            }
            camera.transform.SetPositionAndRotation(position, rotation);
        }

        private Camera GetTargetCamera()
        {
            if (targetCamera == null && MonoSingletonT<SceneManager>.IsSingletonActive())
            {
                CameraCtr ctr = MonoSingletonT<SceneManager>.Instance.CameraCtr;
                if (ctr != null)
                {
                    targetCamera = ctr.MainCamera;
                }
            }
            return targetCamera;
        }
    }
}
