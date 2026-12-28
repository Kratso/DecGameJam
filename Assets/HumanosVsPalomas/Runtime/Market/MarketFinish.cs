using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>Local finish for the built-in renderer. Leaves HUD and other cameras alone.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    [AddComponentMenu("Humanos vs Palomas/Market Finish")]
    public sealed class MarketFinish : MonoBehaviour
    {
        [SerializeField] Shader shader;
        [Header("Indirect light")]
        [SerializeField, Range(0, 1.5f)] float contact = .95f;
        [SerializeField, Range(.1f, 1)] float radius = .43f;
        [SerializeField, Range(0, .45f)] float glow = .149f;
        [Header("Colour")]
        [SerializeField, Range(.6f, 1.4f)] float exposure = 1;
        [SerializeField, Range(0, 1.5f)] float saturation = 1.053f;
        [SerializeField, Range(0, .3f)] float corners = .073f;
        [SerializeField, Range(0, 1)] float splitTone = .46f;

        static readonly int Grade = Shader.PropertyToID("_Grade");
        static readonly int Lens = Shader.PropertyToID("_Lens");
        static readonly int Glow = Shader.PropertyToID("_Glow");
        static readonly int LightBuffer = Shader.PropertyToID("_Light");

        Camera lens;
        bool requestedDepth;
        Material finish;

        void OnEnable() => lens = GetComponent<Camera>();

        void OnDisable()
        {
            ReleaseDepth();
            if (!finish) return;
            if (Application.isPlaying) Destroy(finish);
            else DestroyImmediate(finish);
            finish = null;
        }

        // Keep any depth request already present on the camera.
        void ReleaseDepth()
        {
            if (requestedDepth && lens)
                lens.depthTextureMode &= ~DepthTextureMode.Depth;
            requestedDepth = false;
        }

        // Orthographic overview and lower quality settings skip the depth pass.
        bool Contacts => contact > 0 && !lens.orthographic &&
            QualitySettings.shadows == ShadowQuality.All &&
            SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.Depth);

        void OnPreCull()
        {
            if (!shader || !shader.isSupported || !Contacts)
                ReleaseDepth();
            else if ((lens.depthTextureMode & DepthTextureMode.Depth) == 0)
            {
                lens.depthTextureMode |= DepthTextureMode.Depth;
                requestedDepth = true;
            }
        }

        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (!shader || !shader.isSupported)
            {
                Graphics.Blit(source, destination);
                return;
            }
            if (!finish)
                finish = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            else if (finish.shader != shader)
                finish.shader = shader;

            finish.SetVector(Grade, new Vector4(exposure, saturation, corners, splitTone));
            bool contacts = Contacts;
            float amount = QualitySettings.shadows == ShadowQuality.Disable || lens.orthographic ? 0 : glow;
            if (!contacts && amount <= 0)
            {
                Graphics.Blit(source, destination, finish, 3);
                return;
            }

            var projection = lens.projectionMatrix;
            finish.SetVector(Lens, new Vector4(2 / projection.m00, 2 / projection.m11, radius, contacts ? contact : 0));
            finish.SetFloat(Glow, amount);
            int w = Mathf.Max(1, source.width / 2);
            int h = Mathf.Max(1, source.height / 2);
            var buffer = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var blur = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            buffer.filterMode = blur.filterMode = FilterMode.Bilinear;
            buffer.wrapMode = blur.wrapMode = TextureWrapMode.Clamp;
            try
            {
                Graphics.Blit(source, buffer, finish, 0);
                Graphics.Blit(buffer, blur, finish, 1);
                finish.SetTexture(LightBuffer, blur);
                Graphics.Blit(source, destination, finish, 2);
            }
            finally
            {
                finish.SetTexture(LightBuffer, null);
                RenderTexture.ReleaseTemporary(blur);
                RenderTexture.ReleaseTemporary(buffer);
            }
        }
    }
}
