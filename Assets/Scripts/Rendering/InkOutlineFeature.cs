using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace ChangingCard.Rendering
{
    /// <summary>
    /// Чернильный контур рисованного мира: после прозрачных объектов, до пост-обработки, обводит силуэты и рёбра
    /// по глубине и нормалям и накладывает бумагу листа. Выполняется только при активном <see cref="InkOutlineVolume"/>,
    /// поэтому сцены без этого компонента в Volume (меню, поезд) не меняются.
    /// </summary>
    public sealed class InkOutlineFeature : ScriptableRendererFeature
    {
        [SerializeField] private Shader shader;
        [SerializeField] private Texture2D paper;

        private Material material;
        private InkOutlinePass pass;

        /// <inheritdoc />
        public override void Create()
        {
            if (shader == null)
            {
                shader = Shader.Find("Hidden/ChangingCard/InkOutline");
            }

            pass = new InkOutlinePass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
        }

        /// <inheritdoc />
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            CameraType type = renderingData.cameraData.cameraType;
            if (shader == null || (type != CameraType.Game && type != CameraType.SceneView))
            {
                return;
            }

            var settings = VolumeManager.instance.stack.GetComponent<InkOutlineVolume>();
            if (settings == null || !settings.IsActive())
            {
                return;
            }

            if (material == null)
            {
                material = CoreUtils.CreateEngineMaterial(shader);
            }

            pass.Setup(material, settings, paper);
            pass.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            renderer.EnqueuePass(pass);
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material);
            material = null;
        }

        /// <summary>Проход Render Graph, добавляющий контуры поверх изображения камеры.</summary>
        private sealed class InkOutlinePass : ScriptableRenderPass
        {
            private static readonly int ParamsId = Shader.PropertyToID("_InkParams");
            private static readonly int Params2Id = Shader.PropertyToID("_InkParams2");
            private static readonly int LineColorId = Shader.PropertyToID("_InkLineColor");
            private static readonly int PaperId = Shader.PropertyToID("_InkPaperMap");

            private Material material;

            /// <summary>Передаёт проходу материал и параметры постобработки текущей камеры.</summary>
            /// <param name="target">Объект, на который направлено действие.</param>
            /// <param name="settings">Параметры настройки компонента.</param>
            /// <param name="paper">Текстура бумажной фактуры.</param>
            public void Setup(Material target, InkOutlineVolume settings, Texture2D paper)
            {
                material = target;
                // Толщина задана для 1080p и масштабируется с высотой кадра, чтобы линии не «худели» в 4K.
                float scale = Mathf.Max(0.5f, Screen.height / 1080f);
                material.SetVector(ParamsId, new Vector4(settings.intensity.value, settings.thickness.value * scale,
                                                         settings.depthSensitivity.value, settings.normalSensitivity.value));
                material.SetVector(Params2Id, new Vector4(settings.wobble.value * scale, settings.paperOverlay.value,
                                                          settings.fadeDistance.value, settings.paperScale.value));
                material.SetColor(LineColorId, settings.inkColor.value);
                material.SetTexture(PaperId, paper != null ? paper : Texture2D.grayTexture);
            }

            /// <summary>Записывает проход контуров и его ресурсы в граф рендеринга.</summary>
            /// <param name="renderGraph">Граф, в который регистрируется проход рендеринга.</param>
            /// <param name="frameData">Данные текущего кадра, доступные проходу рендеринга.</param>
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer || material == null)
                {
                    return;
                }

                TextureHandle source = resources.activeColorTexture;
                TextureDesc desc = renderGraph.GetTextureDesc(source);
                desc.name = "_InkOutlineColor";
                desc.clearBuffer = false;
                TextureHandle destination = renderGraph.CreateTexture(desc);

                var parameters = new RenderGraphUtils.BlitMaterialParameters(source, destination, material, 0);
                using (IBaseRenderGraphBuilder builder = renderGraph.AddBlitPass(parameters, "Ink Outline", returnBuilder: true))
                {
                    // Шейдер читает глобальные текстуры глубины и нормалей камеры.
                    builder.UseAllGlobalTextures(true);
                }

                resources.cameraColor = destination;
            }
        }
    }
}
