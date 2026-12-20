using System.Collections.Generic;
using System.Linq;
using ChangingCard.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ChangingCard.Environment.EditorTools
{
    /// <summary>
    /// Художественный проход салуна «чернила на старой бумаге»: переводит материалы сцены на общий шейдер
    /// <c>ChangingCard/Ink Paper Lit</c> (материалы только салуна — на месте, общие с меню/поездом — через копии
    /// M_Ink_* в Assets/Saloon/Materials/Ink, которые назначаются лишь объектам салуна), перестраивает заднюю стойку
    /// (длинные полки во всю стену вместо зеркала), расставляет бутылки и посуду, настраивает свет, Volume салуна
    /// и чернильный контур. Повторный запуск обновляет те же объекты и ассеты, а не создаёт дубликаты.
    /// Игровые объекты (стол, линии, колоды, жетоны, точки боя, камера) не перемещаются.
    /// </summary>
    public static class SaloonInkArtPass
    {
        private const string ScenePath = "Assets/Scenes/Saloon.unity";
        private const string InkShaderName = "ChangingCard/Ink Paper Lit";
        private const string PaperPath = "Assets/Shared/Ink/Textures/T_Ink_Paper.png";
        private const string HatchPath = "Assets/Shared/Ink/Textures/T_Ink_Hatch.png";
        private const string OutlineShaderPath = "Assets/Shared/Ink/Shaders/InkOutline.shader";
        private const string TextureFolder = "Assets/Saloon/Textures/Ink";
        private const string MaterialFolder = "Assets/Saloon/Materials/Ink";
        private const string MeshPath = "Assets/Saloon/Meshes/Saloon_InkBackBar.asset";
        private const string VolumeProfilePath = "Assets/Saloon/Settings/Saloon_VolumeProfile.asset";
        private static readonly string[] RendererPaths = { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" };

        /// <summary>Материал рисованного босса в салуне (копия портрета босса на шейдере туши).</summary>
        public const string BossMaterialPath = MaterialFolder + "/M_Ink_BossIllustration.mat";

        // Задняя стойка: во всю ширину зала (внутренние грани боковых стен — x = ±4.45).
        private const float BarHalfWidth = 4.45f;
        private const float BarZ = 2.48f;
        private const float ShelfDepth = 0.30f;
        private const float ShelfThickness = 0.035f;
        private const float CabinetTopY = 1.04f;
        private const float UprightTopY = 2.68f;
        private static readonly float[] ShelfY = { 1.40f, 1.75f, 2.10f, 2.45f };
        private static readonly float[] UprightX = { -4.40f, -2.95f, -1.48f, 0f, 1.48f, 2.95f, 4.40f };
        private const float UprightWidth = 0.08f;

        // Центр таблички «NO CREDIT» (ширина ~0.56 м): справа от хозяйки, под настенной лампой.
        private const float SignX = 1.06f;

        /// <summary>Варианты художественной обработки материалов салуна.</summary>
        private enum Style
        {
            Wood, Wall, Floor, Felt, Metal, Glass, GlassClear, GlassTransparent, Paper, Ceramic, Flame, Skin, Token, Zone, Boss
        }

        /// <summary>Параметры импорта и настройки материала для художественной обработки.</summary>
        private sealed class MaterialSpec
        {
            public string Source;
            public Style Style;
            public string Texture;
            public bool InPlace;
        }

        // Материалы только салуна переводятся на месте; остальные копируются (их используют меню и поезд).
        private static readonly MaterialSpec[] Specs =
        {
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Saloon_Wood_Counter.mat", Style = Style.Wood, Texture = "T_Ink_Wood_Planks", InPlace = true },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Saloon_Wood_Dark.mat", Style = Style.Wood, Texture = "T_Ink_Wood_Dark", InPlace = true },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Saloon_Wood_CounterTop.mat", Style = Style.Wood, Texture = "T_Ink_Wood_Top", InPlace = true },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Saloon_BackWall.mat", Style = Style.Wall, Texture = "T_Ink_Wood_Dark", InPlace = true },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Saloon_Ceiling.mat", Style = Style.Wall, Texture = "T_Ink_Wood_Dark", InPlace = true },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Saloon_Floor.mat", Style = Style.Floor, Texture = "T_Ink_Floor", InPlace = true },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Saloon_Wallpaper.mat", Style = Style.Wall, Texture = "T_Ink_Wallpaper", InPlace = true },
            new MaterialSpec { Source = "Assets/Shared/Materials/M_PlayMat.mat", Style = Style.Felt, Texture = "T_Ink_Felt" },
            new MaterialSpec { Source = "Assets/Shared/Materials/M_Prop_Brass.mat", Style = Style.Metal },
            new MaterialSpec { Source = "Assets/Shared/Materials/M_Prop_Iron_Dark.mat", Style = Style.Metal },
            new MaterialSpec { Source = "Assets/Shared/Materials/M_Prop_Glass_Clear.mat", Style = Style.GlassClear },
            new MaterialSpec { Source = "Assets/Shared/Materials/M_Zone_Deck.mat", Style = Style.Zone },
            new MaterialSpec { Source = "Assets/Shared/Materials/M_Zone_ConsumableArea.mat", Style = Style.Zone },
            new MaterialSpec { Source = "Assets/Shared/Materials/M_Zone_ConsumableSlot.mat", Style = Style.Zone },
            new MaterialSpec { Source = "Assets/Shared/Materials/M_Zone_PlayerSlot.mat", Style = Style.Zone },
            new MaterialSpec { Source = "Assets/Shared/Materials/M_Zone_OpponentSlot.mat", Style = Style.Zone },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Prop_Gilt.mat", Style = Style.Metal },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Prop_Glass_Amber.mat", Style = Style.Glass },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Prop_Glass_Green.mat", Style = Style.Glass },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Prop_Glass_Chimney.mat", Style = Style.GlassTransparent },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Prop_Label_Paper.mat", Style = Style.Paper },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Prop_Label_Dark.mat", Style = Style.Paper },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Prop_Paint_Cream.mat", Style = Style.Paper },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Prop_Cork.mat", Style = Style.Ceramic },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Prop_Wax_Red.mat", Style = Style.Ceramic },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Prop_Wood_Frame.mat", Style = Style.Wood },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Prop_Stoneware_Cream.mat", Style = Style.Ceramic },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Prop_Stoneware_Brown.mat", Style = Style.Ceramic },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Prop_LampFont_Green.mat", Style = Style.Ceramic },
            new MaterialSpec { Source = "Assets/Saloon/Materials/M_Prop_Flame.mat", Style = Style.Flame },
            new MaterialSpec { Source = "Assets/Battle/Materials/M_Battle_Token.mat", Style = Style.Token },
            new MaterialSpec { Source = "Assets/Battle/Materials/M_Battle_HandSkin.mat", Style = Style.Skin },
            new MaterialSpec { Source = "Assets/Battle/Materials/M_Battle_HandCuff.mat", Style = Style.Paper },
            new MaterialSpec { Source = "Assets/Battle/Materials/M_Battle_BossPortrait.mat", Style = Style.Boss }
        };

        /// <summary>
        /// Открывает сцену салуна, применяет художественный проход и сохраняет сцену.
        /// </summary>
        [MenuItem("ChangingCard/Saloon/Apply Ink Art Pass")]
        public static void ApplyToScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Apply();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"{nameof(SaloonInkArtPass)}: Saloon ink art pass applied.");
        }

        /// <summary>
        /// Применяет проход к уже открытой сцене салуна (без сохранения).
        /// </summary>
        public static void Apply()
        {
            Shader shader = Shader.Find(InkShaderName);
            if (shader == null)
            {
                Debug.LogError($"{nameof(SaloonInkArtPass)}: shader {InkShaderName} not found.");
                return;
            }

            ImportTextures();
            Dictionary<Material, Material> map = BuildMaterials(shader);
            Material darkGlass = Variant(map, "Assets/Saloon/Materials/M_Prop_Glass_Amber.mat", "M_Ink_Glass_Smoke", new Color(0.24f, 0.15f, 0.10f));
            Material redLabel = Variant(map, "Assets/Saloon/Materials/M_Prop_Label_Paper.mat", "M_Ink_Label_Red", new Color(0.58f, 0.20f, 0.14f));

            RemoveMirror();
            RebuildBackBar(map);
            AdjustWallLamps();
            MoveHangingLamp();
            DressBackBar(map, darkGlass, redLabel);
            AssignMaterials(map);
            SetupLighting();
            SetupVolume();
            SetupRendererFeatures();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ textures

        /// <summary>Импортирует текстуры художественного оформления салуна.</summary>
        private static void ImportTextures()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TextureFolder, "Assets/Shared/Ink/Textures" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    continue;
                }

                // Бумага и штриховка — данные (линейные), рисованные заливки — цвет.
                bool data = path == PaperPath || path == HatchPath;
                bool tiled = !path.EndsWith("T_Ink_Felt.png");
                bool changed = importer.sRGBTexture == data || importer.wrapMode != (tiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp)
                               || importer.anisoLevel != 4 || !importer.mipmapEnabled;
                if (!changed)
                {
                    continue;
                }

                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = !data;
                importer.wrapMode = tiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 4;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------------ materials

        /// <summary>Готовит набор материалов для стилизации салуна.</summary>
        /// <param name="shader">Шейдер создаваемого материала.</param>
        private static Dictionary<Material, Material> BuildMaterials(Shader shader)
        {
            EnsureFolder(MaterialFolder);
            var paper = AssetDatabase.LoadAssetAtPath<Texture2D>(PaperPath);
            var hatch = AssetDatabase.LoadAssetAtPath<Texture2D>(HatchPath);
            var map = new Dictionary<Material, Material>();
            foreach (MaterialSpec spec in Specs)
            {
                var source = AssetDatabase.LoadAssetAtPath<Material>(spec.Source);
                if (source == null)
                {
                    continue;
                }

                Material target;
                if (spec.InPlace)
                {
                    target = source;
                    target.shader = shader;
                }
                else
                {
                    string name = spec.Style == Style.Boss ? "M_Ink_BossIllustration" : "M_Ink_" + StripPrefix(source.name);
                    target = InkCopy(source, $"{MaterialFolder}/{name}.mat", shader);
                }

                Configure(target, spec.Style, paper, hatch);
                if (!string.IsNullOrEmpty(spec.Texture))
                {
                    target.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{spec.Texture}.png"));
                }

                EditorUtility.SetDirty(target);
                map[source] = target;
            }

            return map;
        }

        /// <summary>Создаёт копию материала со свойствами рисованного шейдера.</summary>
        /// <param name="source">Источник эффекта или исходный объект.</param>
        /// <param name="path">Путь к объекту или файлу.</param>
        /// <param name="shader">Шейдер создаваемого материала.</param>
        private static Material InkCopy(Material source, string path, Shader shader)
        {
            var target = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (target == null)
            {
                target = new Material(shader) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(target, path);
            }

            target.shader = shader;
            target.SetTexture("_BaseMap", source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : null);
            target.SetTextureScale("_BaseMap", source.HasProperty("_BaseMap") ? source.GetTextureScale("_BaseMap") : Vector2.one);
            target.SetTextureOffset("_BaseMap", source.HasProperty("_BaseMap") ? source.GetTextureOffset("_BaseMap") : Vector2.zero);
            target.SetColor("_BaseColor", source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.white);
            target.SetColor("_EmissionColor", source.HasProperty("_EmissionColor") && source.IsKeywordEnabled("_EMISSION") ? source.GetColor("_EmissionColor") : Color.black);
            return target;
        }

        /// <summary>Цветной вариант уже созданной копии (для разнообразия бутылок и этикеток).</summary>
        /// <param name="map">Соответствие исходных материалов стилизованным вариантам.</param>
        /// <param name="sourcePath">Путь к исходному ассету.</param>
        /// <param name="name">Имя определяемого объекта.</param>
        /// <param name="color">Цвет оформления.</param>
        private static Material Variant(Dictionary<Material, Material> map, string sourcePath, string name, Color color)
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
            if (source == null || !map.TryGetValue(source, out Material ink))
            {
                return null;
            }

            string path = $"{MaterialFolder}/{name}.mat";
            var variant = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (variant == null)
            {
                variant = new Material(ink) { name = name };
                AssetDatabase.CreateAsset(variant, path);
            }

            variant.CopyPropertiesFromMaterial(ink);
            variant.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(variant);
            return variant;
        }

        /// <summary>Убирает служебный префикс из имени материала.</summary>
        /// <param name="name">Имя определяемого объекта.</param>
        private static string StripPrefix(string name)
        {
            foreach (string prefix in new[] { "M_Prop_", "M_Battle_", "M_Shared_", "M_" })
            {
                if (name.StartsWith(prefix))
                {
                    return name.Substring(prefix.Length);
                }
            }

            return name;
        }

        /// <summary>
        /// Характер поверхности по типу: дерево — штриховка и бумага, металл — резкий блик и кромка, стекло — плотная
        /// заливка с бликом и контуром, сукно — спокойное, чтобы карты читались, босс — почти плоская иллюстрация.
        /// </summary>
        /// <param name="m">Материал, которому назначаются параметры рендеринга.</param>
        /// <param name="style">Параметры визуального оформления.</param>
        /// <param name="paper">Текстура бумажной фактуры.</param>
        /// <param name="hatch">Текстура штриховки.</param>
        private static void Configure(Material m, Style style, Texture2D paper, Texture2D hatch)
        {
            m.SetTexture("_PaperMap", paper);
            m.SetTexture("_HatchMap", hatch);
            m.SetColor("_InkColor", new Color(0.12f, 0.08f, 0.06f));
            m.SetColor("_ShadeColor", new Color(0.66f, 0.52f, 0.44f));
            m.SetFloat("_LightBands", 3f);
            m.SetFloat("_BandSoftness", 0.2f);
            m.SetFloat("_LightWrap", 0.3f);
            m.SetFloat("_LightGain", 1f);
            m.SetFloat("_AmbientGain", 2.6f);
            m.SetFloat("_PaperScale", 1.6f);
            m.SetFloat("_PaperStrength", 0.35f);
            m.SetFloat("_StainStrength", 0.3f);
            m.SetFloat("_HatchScale", 2.4f);
            m.SetFloat("_HatchStrength", 0.55f);
            m.SetFloat("_HatchThreshold", 0.6f);
            m.SetFloat("_RimInk", 0f);
            m.SetFloat("_RimWidth", 0.3f);
            m.SetColor("_SpecTint", new Color(1f, 0.9f, 0.7f));
            m.SetFloat("_SpecSize", 0.04f);
            m.SetFloat("_SpecStrength", 0f);
            m.SetFloat("_Flatness", 0f);
            m.SetColor("_FlatTint", Color.white);
            m.SetFloat("_BottomFade", 0f);
            m.SetFloat("_Cull", (float)CullMode.Back);
            SetOpaque(m);

            switch (style)
            {
                case Style.Wall:
                    m.SetFloat("_HatchStrength", 0.5f);
                    m.SetFloat("_StainStrength", 0.4f);
                    break;
                case Style.Floor:
                    m.SetFloat("_HatchStrength", 0.45f);
                    m.SetFloat("_HatchScale", 1.8f);
                    break;
                case Style.Felt:
                    m.SetFloat("_PaperStrength", 0.16f);
                    m.SetFloat("_StainStrength", 0f);
                    m.SetFloat("_HatchStrength", 0.15f);
                    m.SetFloat("_HatchThreshold", 0.3f);
                    m.SetFloat("_BandSoftness", 0.35f);
                    m.SetColor("_ShadeColor", new Color(0.62f, 0.62f, 0.52f));
                    break;
                case Style.Metal:
                    m.SetFloat("_SpecStrength", 0.9f);
                    m.SetFloat("_SpecSize", 0.07f);
                    m.SetFloat("_RimInk", 0.55f);
                    m.SetFloat("_HatchStrength", 0.3f);
                    m.SetFloat("_PaperStrength", 0.2f);
                    break;
                case Style.Glass:
                case Style.GlassClear:
                    // Стекло — плотная заливка приглушённого, «выцветшего» цвета (ограниченная палитра).
                    Color glass = Color.Lerp(m.GetColor("_BaseColor"), new Color(0.40f, 0.30f, 0.20f), 0.3f);
                    glass.a = 1f;
                    if (style == Style.GlassClear)
                    {
                        glass = new Color(0.66f, 0.70f, 0.62f, 1f);
                    }

                    m.SetColor("_BaseColor", glass);
                    m.SetFloat("_SpecStrength", 1.1f);
                    m.SetFloat("_SpecSize", 0.05f);
                    m.SetFloat("_RimInk", style == Style.GlassClear ? 0.75f : 0.6f);
                    m.SetFloat("_RimWidth", 0.32f);
                    m.SetFloat("_HatchStrength", 0.25f);
                    m.SetFloat("_PaperStrength", 0.2f);
                    m.SetFloat("_StainStrength", 0.1f);
                    m.SetFloat("_LightWrap", 0.5f);
                    break;
                case Style.GlassTransparent:
                    m.SetFloat("_SpecStrength", 0.8f);
                    m.SetFloat("_RimInk", 0.8f);
                    m.SetFloat("_HatchStrength", 0f);
                    m.SetFloat("_PaperStrength", 0.1f);
                    SetTransparent(m);
                    break;
                case Style.Paper:
                    m.SetFloat("_PaperStrength", 0.55f);
                    m.SetFloat("_StainStrength", 0.45f);
                    m.SetFloat("_HatchStrength", 0.35f);
                    break;
                case Style.Ceramic:
                    m.SetFloat("_SpecStrength", 0.35f);
                    m.SetFloat("_SpecSize", 0.03f);
                    m.SetFloat("_RimInk", 0.45f);
                    m.SetFloat("_HatchStrength", 0.35f);
                    break;
                case Style.Flame:
                    m.SetFloat("_Flatness", 1f);
                    m.SetColor("_FlatTint", new Color(1.6f, 1.3f, 0.9f));
                    m.SetFloat("_HatchStrength", 0f);
                    m.SetFloat("_PaperStrength", 0f);
                    m.SetFloat("_StainStrength", 0f);
                    break;
                case Style.Skin:
                    m.SetFloat("_RimInk", 0.5f);
                    m.SetFloat("_RimWidth", 0.25f);
                    m.SetFloat("_HatchStrength", 0.2f);
                    m.SetFloat("_PaperStrength", 0.2f);
                    m.SetFloat("_LightWrap", 0.6f);
                    m.SetFloat("_AmbientGain", 2.2f);
                    break;
                case Style.Token:
                    m.SetFloat("_PaperStrength", 0.45f);
                    m.SetFloat("_HatchStrength", 0.15f);
                    m.SetFloat("_RimInk", 0f);
                    break;
                case Style.Zone:
                    m.SetFloat("_PaperStrength", 0.3f);
                    m.SetFloat("_HatchStrength", 0.1f);
                    break;
                case Style.Boss:
                    // Плоская иллюстрация: свет ламп лишь слегка окрашивает рисунок, без штриховки и пятен;
                    // силуэт — срез по альфе со сглаживанием (alpha to coverage), нижний край растворяется в туши.
                    m.SetFloat("_Flatness", 0.72f);
                    m.SetColor("_FlatTint", new Color(1f, 0.95f, 0.88f));
                    m.SetFloat("_HatchStrength", 0f);
                    m.SetFloat("_PaperStrength", 0.12f);
                    m.SetFloat("_StainStrength", 0.08f);
                    m.SetFloat("_LightWrap", 0.8f);
                    m.SetFloat("_AmbientGain", 2.4f);
                    m.SetFloat("_BottomFade", 0.07f);
                    m.SetFloat("_Cull", (float)CullMode.Off);
                    m.SetFloat("_AlphaClip", 1f);
                    m.SetFloat("_Cutoff", 0.5f);
                    m.SetFloat("_AlphaToMask", 1f);
                    m.EnableKeyword("_ALPHATEST_ON");
                    m.SetOverrideTag("RenderType", "TransparentCutout");
                    m.renderQueue = (int)RenderQueue.AlphaTest;
                    break;
            }
        }

        /// <summary>Настраивает непрозрачный режим рендеринга материала.</summary>
        /// <param name="m">Материал, которому назначаются параметры рендеринга.</param>
        private static void SetOpaque(Material m)
        {
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", 1f);
            m.SetFloat("_AlphaClip", 0f);
            m.SetFloat("_AlphaToMask", 0f);
            m.DisableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "Opaque");
            m.renderQueue = (int)RenderQueue.Geometry;
        }

        /// <summary>Настраивает прозрачный режим рендеринга материала.</summary>
        /// <param name="m">Материал, которому назначаются параметры рендеринга.</param>
        private static void SetTransparent(Material m)
        {
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        /// <summary>Заменяет материалы объектов сцены подготовленными вариантами.</summary>
        /// <param name="map">Соответствие исходных материалов стилизованным вариантам.</param>
        private static void AssignMaterials(Dictionary<Material, Material> map)
        {
            foreach (Renderer renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                if (renderer.gameObject.scene.path != ScenePath)
                {
                    continue;
                }

                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] != null && map.TryGetValue(materials[i], out Material ink) && ink != materials[i])
                    {
                        materials[i] = ink;
                        changed = true;
                    }
                }

                if (changed)
                {
                    renderer.sharedMaterials = materials;
                    EditorUtility.SetDirty(renderer);
                }
            }
        }

        // ------------------------------------------------------------------ back bar

        /// <summary>Зеркало за стойкой удаляется целиком: рама и стекло существовали только ради него.</summary>
        private static void RemoveMirror()
        {
            Transform mirror = Find("Saloon/Environment/Props/Mirror");
            if (mirror != null)
            {
                Object.DestroyImmediate(mirror.gameObject);
            }
        }

        /// <summary>
        /// Задняя стойка во всю стену: тумба и столешница, задняя панель, стойки-перегородки через ~1.5 м,
        /// четыре ряда полок в каждом пролёте, фриз и карниз. Полки уходят за края кадра в обе стороны.
        /// </summary>
        /// <param name="map">Соответствие исходных материалов стилизованным вариантам.</param>
        private static void RebuildBackBar(Dictionary<Material, Material> map)
        {
            Transform backBar = Find("Saloon/Environment/BackBar");
            Material dark = Ink(map, "Assets/Saloon/Materials/M_Saloon_Wood_Dark.mat");
            Material counter = Ink(map, "Assets/Saloon/Materials/M_Saloon_Wood_Counter.mat");

            // Прежние короткие полки заменяются полками по пролётам.
            foreach (Transform child in backBar.Cast<Transform>().ToArray())
            {
                if (child.name.StartsWith("Shelf_Left_") || child.name.StartsWith("Shelf_Right_"))
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }

            float width = BarHalfWidth * 2f;
            Box(backBar, "BackBar_Cabinet", new Vector3(0f, 0.50f, 2.45f), new Vector3(width, 1.0f, 0.40f), dark, false);
            Box(backBar, "BackBar_CabinetTop", new Vector3(0f, 1.02f, 2.43f), new Vector3(width, 0.04f, 0.46f), counter, true);
            float panelHeight = UprightTopY - CabinetTopY;
            Box(backBar, "BackBar_BackPanel", new Vector3(0f, CabinetTopY + panelHeight * 0.5f, 2.64f), new Vector3(width, panelHeight, 0.02f), dark, false);

            for (int i = 0; i < UprightX.Length; i++)
            {
                Box(backBar, $"BackBar_Upright_{i + 1:00}", new Vector3(UprightX[i], CabinetTopY + panelHeight * 0.5f, BarZ - 0.01f),
                    new Vector3(UprightWidth, panelHeight, ShelfDepth + 0.02f), dark, false);
            }

            for (int row = 0; row < ShelfY.Length; row++)
            {
                for (int bay = 0; bay < UprightX.Length - 1; bay++)
                {
                    float left = UprightX[bay] + UprightWidth * 0.5f;
                    float right = UprightX[bay + 1] - UprightWidth * 0.5f;
                    Box(backBar, $"BackBar_Shelf_{row + 1}_{bay + 1}", new Vector3((left + right) * 0.5f, ShelfY[row], BarZ),
                        new Vector3(right - left, ShelfThickness, ShelfDepth), counter, true);
                }
            }

            Box(backBar, "BackBar_Frieze", new Vector3(0f, UprightTopY + 0.06f, 2.50f), new Vector3(width, 0.12f, 0.28f), dark, true);
            Box(backBar, "BackBar_Crown", new Vector3(0f, UprightTopY + 0.18f, 2.48f), new Vector3(width, 0.12f, 0.38f), counter, true);

            // Табличка «NO CREDIT» на тумбе — в середину пролёта, чтобы её не пересекала стойка-перегородка.
            Transform sign = Find("Saloon/Environment/Props/Sign_NoCredit");
            if (sign != null)
            {
                sign.position = new Vector3(SignX, sign.position.y, sign.position.z);
            }
        }

        /// <summary>
        /// Настенные лампы — чуть вперёд, чтобы стекло не касалось кромки полок; в крайних пролётах добавляется
        /// ещё по такой же лампе, чтобы длинная стойка не тонула в темноте у краёв кадра.
        /// </summary>
        private static void AdjustWallLamps()
        {
            foreach (string side in new[] { "L", "R" })
            {
                Transform lamp = Find($"Saloon/Environment/Props/Lamps/WallLamp_{side}");
                Transform light = Find($"Saloon/Lighting/Light_WallLamp_{side}");
                if (lamp == null)
                {
                    continue;
                }

                lamp.localPosition = new Vector3(lamp.localPosition.x, lamp.localPosition.y, -0.04f);
                if (light != null)
                {
                    light.position = new Vector3(light.position.x, light.position.y, 2.17f);
                }

                float outerX = (side == "L" ? -1f : 1f) * (UprightX[UprightX.Length - 1] + UprightX[UprightX.Length - 2]) * 0.5f;
                Transform outer = lamp.parent.Find($"WallLamp_{side}2");
                if (outer == null)
                {
                    outer = Object.Instantiate(lamp.gameObject, lamp.parent).transform;
                    outer.name = $"WallLamp_{side}2";
                }

                outer.localPosition = new Vector3(outerX, lamp.localPosition.y, lamp.localPosition.z);
                outer.localRotation = lamp.localRotation;
                if (light != null)
                {
                    Transform outerLight = light.parent.Find($"Light_WallLamp_{side}2");
                    if (outerLight == null)
                    {
                        outerLight = Object.Instantiate(light.gameObject, light.parent).transform;
                        outerLight.name = $"Light_WallLamp_{side}2";
                    }

                    outerLight.position = new Vector3(outerX, light.position.y, light.position.z);
                }
            }
        }

        /// <summary>
        /// Левая висячая лампа — ближе к середине: на прежнем месте её пламя светилось прямо под строкой фазы
        /// босса в левом верхнем углу интерфейса и мешало читать текст. Лампа и её источник света сдвигаются вместе.
        /// </summary>
        private static void MoveHangingLamp()
        {
            const float x = -1.0f;
            Transform lamp = Find("Saloon/Environment/Props/Lamps/HangingLamp_A");
            Transform light = Find("Saloon/Lighting/Light_HangingLamp_A");
            if (lamp != null)
            {
                lamp.position = new Vector3(x, lamp.position.y, lamp.position.z);
            }

            if (light != null)
            {
                light.position = new Vector3(x, light.position.y, light.position.z);
            }
        }

        /// <summary>Описание предмета для расстановки на полках салуна.</summary>
        private sealed class Item
        {
            public string Name;
            public string Model;
            public float Weight;
            public bool Primitive;
        }

        private static readonly Item[] Items =
        {
            new Item { Name = "Bottle_Whiskey", Model = "Assets/Saloon/Models/SM_Bottle_Whiskey.fbx", Weight = 3f },
            new Item { Name = "Bottle_Wine", Model = "Assets/Saloon/Models/SM_Bottle_Wine.fbx", Weight = 2.2f },
            new Item { Name = "Bottle_Square", Model = "Assets/Saloon/Models/SM_Bottle_Square.fbx", Weight = 2f },
            new Item { Name = "Jug_Stoneware", Model = "Assets/Saloon/Models/SM_Jug_Stoneware.fbx", Weight = 0.6f },
            new Item { Name = "Glass_Tumbler", Model = "Assets/Saloon/Models/SM_Glass_Tumbler.fbx", Weight = 0.9f },
            new Item { Name = "Glass_Shot", Model = "Assets/Saloon/Models/SM_Glass_Shot.fbx", Weight = 0.6f },
            new Item { Name = "CigarBox", Primitive = true, Weight = 0.35f }
        };

        /// <summary>
        /// Наполнение полок: в каждом пролёте и ряду предметы ставятся слева направо с неровными промежутками,
        /// группами и пустыми местами (зерно генератора фиксировано — раскладка повторяется). Высота каждого предмета
        /// проверяется по просвету ряда, поэтому ничего не входит в полку выше. За боссом пролёты заполнены реже.
        /// </summary>
        /// <param name="map">Соответствие исходных материалов стилизованным вариантам.</param>
        /// <param name="darkGlass">Материал тёмного стекла.</param>
        /// <param name="redLabel">Материал красной этикетки реквизита.</param>
        private static void DressBackBar(Dictionary<Material, Material> map, Material darkGlass, Material redLabel)
        {
            Transform props = Find("Saloon/Environment/Props");
            Transform dressing = props.Find("BackBarDressing");
            if (dressing == null)
            {
                dressing = new GameObject("BackBarDressing").transform;
                dressing.SetParent(props, false);
            }

            foreach (Transform child in dressing.Cast<Transform>().ToArray())
            {
                Object.DestroyImmediate(child.gameObject);
            }

            var rows = new List<(float bottom, float clearance)> { (CabinetTopY, ShelfY[0] - ShelfThickness * 0.5f - CabinetTopY) };
            for (int i = 0; i < ShelfY.Length; i++)
            {
                float top = ShelfY[i] + ShelfThickness * 0.5f;
                float ceiling = i + 1 < ShelfY.Length ? ShelfY[i + 1] - ShelfThickness * 0.5f : UprightTopY;
                rows.Add((top, ceiling - top));
            }

            for (int bay = 0; bay < UprightX.Length - 1; bay++)
            {
                float left = UprightX[bay] + UprightWidth * 0.5f + 0.03f;
                float right = UprightX[bay + 1] - UprightWidth * 0.5f - 0.03f;
                bool behindBoss = Mathf.Abs((left + right) * 0.5f) < 1f;
                for (int row = 0; row < rows.Count; row++)
                {
                    var group = new GameObject($"Bay{bay + 1}_Row{row}").transform;
                    group.SetParent(dressing, false);
                    var random = new System.Random(1009 * (bay + 1) + 37 * (row + 1));
                    FillRow(group, random, left, right, rows[row].bottom, rows[row].clearance - 0.012f, row, behindBoss, map, darkGlass, redLabel);
                }
            }

            // Бочонки на тумбе в крайних пролётах.
            Keg(dressing, new Vector3(-3.72f, CabinetTopY, 2.44f), map);
            Keg(dressing, new Vector3(3.66f, CabinetTopY, 2.44f), map);
        }

        /// <summary>Расставляет декоративные предметы на выбранной полке.</summary>
        /// <param name="group">Родительская группа объектов.</param>
        /// <param name="random">Генератор случайных чисел этой операции.</param>
        /// <param name="left">Левая граница области.</param>
        /// <param name="right">Правая граница области.</param>
        /// <param name="bottom">Нижняя координата области размещения.</param>
        /// <param name="clearance">Свободный отступ вокруг объекта.</param>
        /// <param name="row">Индекс ряда.</param>
        /// <param name="behindBoss">Признак расположения предметов за персонажем босса.</param>
        /// <param name="map">Соответствие исходных материалов стилизованным вариантам.</param>
        /// <param name="darkGlass">Материал тёмного стекла.</param>
        /// <param name="redLabel">Материал красной этикетки реквизита.</param>
        private static void FillRow(Transform group, System.Random random, float left, float right, float bottom, float clearance, int row,
                                    bool behindBoss, Dictionary<Material, Material> map, Material darkGlass, Material redLabel)
        {
            float x = left + (float)random.NextDouble() * 0.12f;
            int index = 0;
            while (x < right)
            {
                // Пустые места и пары/группы: то широкий промежуток, то плотная кучка.
                double roll = random.NextDouble();
                if (roll < (behindBoss ? 0.32 : 0.12))
                {
                    x += 0.10f + (float)random.NextDouble() * 0.22f;
                    continue;
                }

                // На тумбе — справа табличка «NO CREDIT», рядом с ней ничего не ставится; бочонки по краям.
                if (row == 0 && ((x > SignX - 0.38f && x < SignX + 0.30f) || Mathf.Abs(x) > 3.35f))
                {
                    x += 0.05f;
                    continue;
                }

                Item item = Pick(random, clearance);
                if (item == null)
                {
                    break;
                }

                GameObject go = Spawn(item, group, map, random, darkGlass, redLabel);
                Bounds bounds = LocalBounds(go);
                float scale = Mathf.Min(1f, clearance / Mathf.Max(0.01f, bounds.size.y)) * (0.92f + (float)random.NextDouble() * 0.12f);
                scale = Mathf.Min(scale, clearance / Mathf.Max(0.01f, bounds.size.y));
                go.transform.localScale = Vector3.one * scale;
                // Поворот вокруг вертикали: место по описанной окружности основания, чтобы соседи не касались при любом угле.
                float halfWidth = new Vector2(bounds.size.x, bounds.size.z).magnitude * scale * 0.5f;
                if (x + halfWidth * 2f > right)
                {
                    Object.DestroyImmediate(go);
                    break;
                }

                float depthRoom = Mathf.Max(0f, (ShelfDepth - 0.04f) * 0.5f - halfWidth);
                float z = BarZ + ((float)random.NextDouble() * 2f - 1f) * Mathf.Min(0.035f, depthRoom);
                go.transform.position = new Vector3(x + halfWidth, bottom - bounds.min.y * scale, z);
                go.name = $"{item.Name}_{++index:00}";
                x += halfWidth * 2f + 0.008f + (float)(random.NextDouble() * random.NextDouble()) * 0.07f;

                // Иногда на стакан ставится второй (стопка посуды), если хватает высоты.
                if (item.Name == "Glass_Tumbler" && random.NextDouble() < 0.4 && bounds.size.y * scale * 2.05f < clearance)
                {
                    GameObject top = Spawn(item, group, map, random, darkGlass, redLabel);
                    top.transform.localScale = go.transform.localScale;
                    top.transform.position = go.transform.position + Vector3.up * (bounds.size.y * scale + 0.002f);
                    top.name = go.name + "_Stack";
                }
            }
        }

        /// <summary>Выбирает декоративный предмет с учётом доступной высоты.</summary>
        /// <param name="random">Генератор случайных чисел этой операции.</param>
        /// <param name="clearance">Свободный отступ вокруг объекта.</param>
        private static Item Pick(System.Random random, float clearance)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float total = Items.Sum(i => i.Weight);
                double roll = random.NextDouble() * total;
                foreach (Item item in Items)
                {
                    roll -= item.Weight;
                    if (roll > 0)
                    {
                        continue;
                    }

                    // Высокие бутылки не помещаются в верхний ряд под фризом.
                    bool tall = item.Name.StartsWith("Bottle");
                    if (!tall || clearance > 0.3f)
                    {
                        return item;
                    }

                    break;
                }
            }

            return Items.First(i => i.Name == "Glass_Tumbler");
        }

        /// <summary>Создаёт декоративный предмет на полке и назначает материалы.</summary>
        /// <param name="item">Определение предмета.</param>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="map">Соответствие исходных материалов стилизованным вариантам.</param>
        /// <param name="random">Генератор случайных чисел этой операции.</param>
        /// <param name="darkGlass">Материал тёмного стекла.</param>
        /// <param name="redLabel">Материал красной этикетки реквизита.</param>
        private static GameObject Spawn(Item item, Transform parent, Dictionary<Material, Material> map, System.Random random, Material darkGlass, Material redLabel)
        {
            GameObject go;
            if (item.Primitive)
            {
                go = CigarBox(parent, map, random);
            }
            else
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(item.Model);
                go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
                var renderer = go.GetComponent<Renderer>();
                Material[] materials = renderer.sharedMaterials.Select(m => m != null && map.TryGetValue(m, out Material ink) ? ink : m).ToArray();
                if (item.Name == "Bottle_Whiskey" && darkGlass != null && random.NextDouble() < 0.3)
                {
                    materials[0] = darkGlass;
                }

                if (item.Name.StartsWith("Bottle") && redLabel != null && materials.Length > 1 && random.NextDouble() < 0.2)
                {
                    materials[1] = redLabel;
                }

                renderer.sharedMaterials = materials;
            }

            go.transform.localRotation = Quaternion.Euler(0f, (float)(random.NextDouble() * 50.0 - 25.0) + (item.Name == "Jug_Stoneware" ? 140f : 0f), 0f);
            go.transform.localScale = Vector3.one;
            return go;
        }

        /// <summary>Собирает декоративную коробку из примитивов.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="map">Соответствие исходных материалов стилизованным вариантам.</param>
        /// <param name="random">Генератор случайных чисел этой операции.</param>
        private static GameObject CigarBox(Transform parent, Dictionary<Material, Material> map, System.Random random)
        {
            var root = new GameObject("CigarBox");
            root.transform.SetParent(parent, false);
            float w = 0.15f + (float)random.NextDouble() * 0.05f;
            Material wood = Ink(map, "Assets/Saloon/Materials/M_Prop_Wood_Frame.mat");
            Material label = Ink(map, "Assets/Saloon/Materials/M_Prop_Label_Paper.mat");
            PrimitiveChild(root.transform, "Body", PrimitiveType.Cube, new Vector3(0f, 0.025f, 0f), new Vector3(w, 0.05f, 0.10f), wood);
            PrimitiveChild(root.transform, "Label", PrimitiveType.Cube, new Vector3(0f, 0.0505f, 0f), new Vector3(w * 0.6f, 0.002f, 0.06f), label);
            return root;
        }

        /// <summary>Собирает декоративный бочонок на указанной опоре.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="bottomCenter">Середина нижней границы объекта.</param>
        /// <param name="map">Соответствие исходных материалов стилизованным вариантам.</param>
        private static void Keg(Transform parent, Vector3 bottomCenter, Dictionary<Material, Material> map)
        {
            var root = new GameObject("Keg").transform;
            root.SetParent(parent, false);
            root.position = bottomCenter;
            Material wood = Ink(map, "Assets/Saloon/Materials/M_Saloon_Wood_Counter.mat");
            Material iron = Ink(map, "Assets/Shared/Materials/M_Prop_Iron_Dark.mat");
            Material brass = Ink(map, "Assets/Shared/Materials/M_Prop_Brass.mat");
            const float radius = 0.15f;
            Quaternion lying = Quaternion.Euler(0f, 0f, 90f);
            // Бочонок лежит в подставке: ось поднята над столешницей, обручи её не касаются.
            const float axis = radius + 0.03f;
            PrimitiveChild(root, "Body", PrimitiveType.Cylinder, new Vector3(0f, axis, 0f), new Vector3(radius * 2f, 0.17f, radius * 2f), wood, lying);
            PrimitiveChild(root, "Hoop_L", PrimitiveType.Cylinder, new Vector3(-0.11f, axis, 0f), new Vector3(radius * 2.06f, 0.012f, radius * 2.06f), iron, lying);
            PrimitiveChild(root, "Hoop_R", PrimitiveType.Cylinder, new Vector3(0.11f, axis, 0f), new Vector3(radius * 2.06f, 0.012f, radius * 2.06f), iron, lying);
            PrimitiveChild(root, "Tap", PrimitiveType.Cylinder, new Vector3(0f, axis - radius * 0.3f, -radius - 0.025f), new Vector3(0.025f, 0.03f, 0.025f), brass, Quaternion.Euler(90f, 0f, 0f));
            PrimitiveChild(root, "Cradle", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0f), new Vector3(0.30f, 0.04f, 0.22f), Ink(map, "Assets/Saloon/Materials/M_Saloon_Wood_Dark.mat"));
        }

        /// <summary>Создаёт примитив нужного размера и материала внутри композиции.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="name">Имя определяемого объекта.</param>
        /// <param name="type">Тип создаваемого объекта или применяемого эффекта.</param>
        /// <param name="localPosition">Позиция относительно родителя.</param>
        /// <param name="scale">Масштаб объекта или эффекта.</param>
        /// <param name="material">Материал создаваемого или настраиваемого объекта.</param>
        /// <param name="rotation">Поворот размещаемого объекта.</param>
        private static void PrimitiveChild(Transform parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 scale, Material material, Quaternion? rotation = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        /// <summary>Вычисляет границы видимой геометрии в локальных координатах объекта.</summary>
        /// <param name="go">Объект Unity, для которого выполняется настройка.</param>
        private static Bounds LocalBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            Quaternion rotation = go.transform.rotation;
            Vector3 position = go.transform.position;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            bool first = true;
            foreach (Renderer r in renderers)
            {
                if (first)
                {
                    bounds = r.bounds;
                    first = false;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }

            go.transform.SetPositionAndRotation(position, rotation);
            return bounds;
        }

        /// <summary>Находит стилизованный вариант материала для исходного ассета.</summary>
        /// <param name="map">Соответствие исходных материалов стилизованным вариантам.</param>
        /// <param name="sourcePath">Путь к исходному ассету.</param>
        private static Material Ink(Dictionary<Material, Material> map, string sourcePath)
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
            return source != null && map.TryGetValue(source, out Material ink) ? ink : source;
        }

        /// <summary>
        /// Брусок с собственным мешем, у которого UV в метрах (текстура дерева не растягивается на длинных досках).
        /// Горизонтальные детали получают волокна вдоль длины.
        /// </summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="name">Имя определяемого объекта.</param>
        /// <param name="center">Координаты центра объекта.</param>
        /// <param name="size">Размер создаваемого объекта.</param>
        /// <param name="material">Материал создаваемого или настраиваемого объекта.</param>
        /// <param name="grainAlongX">Выбирает направление текстурной развёртки вдоль оси X.</param>
        private static void Box(Transform parent, string name, Vector3 center, Vector3 size, Material material, bool grainAlongX)
        {
            Transform t = parent.Find(name);
            if (t == null)
            {
                t = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                t.SetParent(parent, false);
            }

            t.position = center;
            t.rotation = Quaternion.identity;
            t.localScale = Vector3.one;
            t.GetComponent<MeshFilter>().sharedMesh = BoxMesh("InkBox_" + name, size, grainAlongX);
            var renderer = t.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            t.gameObject.isStatic = true;
        }

        /// <summary>Строит геометрию параллелепипеда с развёрткой текстуры.</summary>
        /// <param name="name">Имя определяемого объекта.</param>
        /// <param name="size">Размер создаваемого объекта.</param>
        /// <param name="grainAlongX">Выбирает направление текстурной развёртки вдоль оси X.</param>
        private static Mesh BoxMesh(string name, Vector3 size, bool grainAlongX)
        {
            Mesh mesh = LoadOrCreateMesh(name);
            mesh.Clear();
            Vector3 h = size * 0.5f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            void Face(Vector3 normal, Vector3 u, Vector3 v, float uLength, float vLength)
            {
                int start = vertices.Count;
                Vector3 c = Vector3.Scale(normal, h);
                Vector3 du = u * (uLength * 0.5f);
                Vector3 dv = v * (vLength * 0.5f);
                Vector3[] corners = { c - du - dv, c + du - dv, c + du + dv, c - du + dv };
                Vector2[] faceUv =
                {
                    new Vector2(-uLength, -vLength) * 0.5f, new Vector2(uLength, -vLength) * 0.5f,
                    new Vector2(uLength, vLength) * 0.5f, new Vector2(-uLength, vLength) * 0.5f
                };
                for (int i = 0; i < 4; i++)
                {
                    vertices.Add(corners[i]);
                    normals.Add(normal);
                    Vector2 uv = faceUv[i];
                    uvs.Add(grainAlongX && Mathf.Abs(Vector3.Dot(u, Vector3.right)) > 0.5f ? new Vector2(uv.y, uv.x) : uv);
                }

                triangles.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }

            Face(Vector3.back, Vector3.right, Vector3.up, size.x, size.y);
            Face(Vector3.forward, Vector3.left, Vector3.up, size.x, size.y);
            Face(Vector3.left, Vector3.back, Vector3.up, size.z, size.y);
            Face(Vector3.right, Vector3.forward, Vector3.up, size.z, size.y);
            Face(Vector3.up, Vector3.right, Vector3.forward, size.x, size.z);
            Face(Vector3.down, Vector3.right, Vector3.back, size.x, size.z);

            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>Загружает или создаёт ассет геометрии салуна.</summary>
        /// <param name="name">Имя определяемого объекта.</param>
        private static Mesh LoadOrCreateMesh(string name)
        {
            Mesh mesh = AssetDatabase.LoadAllAssetsAtPath(MeshPath).OfType<Mesh>().FirstOrDefault(m => m.name == name);
            if (mesh != null)
            {
                return mesh;
            }

            mesh = new Mesh { name = name };
            if (AssetDatabase.LoadMainAssetAtPath(MeshPath) == null)
            {
                AssetDatabase.CreateAsset(mesh, MeshPath);
            }
            else
            {
                AssetDatabase.AddObjectToAsset(mesh, MeshPath);
            }

            return mesh;
        }

        // ------------------------------------------------------------------ light, volume, renderer

        /// <summary>
        /// Театральный свет: ключевой прожектор на хозяйку салуна отбрасывает её тень на полки,
        /// заливка спереди слабее (глубже тени), настенные лампы подсвечивают ряды бутылок.
        /// </summary>
        private static void SetupLighting()
        {
            Light key = Find("Saloon/Lighting/Light_OpponentKey")?.GetComponent<Light>();
            if (key != null)
            {
                key.shadows = LightShadows.Soft;
                key.shadowStrength = 0.85f;
                key.intensity = 3.2f;
                key.spotAngle = 62f;
                key.innerSpotAngle = 30f;
                EditorUtility.SetDirty(key);
            }

            Light fill = Find("Saloon/Lighting/Light_Fill_Front")?.GetComponent<Light>();
            if (fill != null)
            {
                fill.intensity = 0.5f;
                EditorUtility.SetDirty(fill);
            }

            foreach (string side in new[] { "L", "R", "L2", "R2" })
            {
                Light lamp = Find($"Saloon/Lighting/Light_WallLamp_{side}")?.GetComponent<Light>();
                if (lamp != null)
                {
                    lamp.intensity = side.Length > 1 ? 1.3f : 0.9f;
                    lamp.range = side.Length > 1 ? 2.6f : 2.2f;
                    EditorUtility.SetDirty(lamp);
                }
            }

            // Мягкая полоса света вдоль полок, чтобы длинная стойка читалась и за краями кадра.
            Transform lighting = Find("Saloon/Lighting");
            Transform wash = lighting.Find("Light_BackBarWash");
            if (wash == null)
            {
                wash = new GameObject("Light_BackBarWash", typeof(Light)).transform;
                wash.SetParent(lighting, false);
            }

            wash.position = new Vector3(0f, 3.3f, 1.55f);
            wash.rotation = Quaternion.Euler(62f, 0f, 0f);
            var washLight = wash.GetComponent<Light>();
            washLight.type = LightType.Spot;
            washLight.color = new Color(1f, 0.78f, 0.55f);
            washLight.intensity = 1.6f;
            washLight.range = 5f;
            washLight.spotAngle = 120f;
            washLight.innerSpotAngle = 60f;
            washLight.shadows = LightShadows.None;
            EditorUtility.SetDirty(washLight);
        }

        /// <summary>Настраивает профиль постобработки сцены салуна.</summary>
        private static void SetupVolume()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                return;
            }

            InkOutlineVolume ink = Component<InkOutlineVolume>(profile);
            ink.intensity.Override(0.85f);
            ink.inkColor.Override(new Color(0.10f, 0.07f, 0.055f));
            ink.thickness.Override(1.15f);
            ink.depthSensitivity.Override(1f);
            ink.normalSensitivity.Override(1f);
            ink.wobble.Override(0.9f);
            ink.paperOverlay.Override(0.09f);
            ink.fadeDistance.Override(9f);
            ink.paperScale.Override(1.4f);

            // Состаренная, но цветная палитра: чуть меньше насыщенности, тёплый бумажный фильтр, плотнее контраст.
            ColorAdjustments color = Component<ColorAdjustments>(profile);
            color.contrast.Override(12f);
            color.saturation.Override(-14f);
            color.colorFilter.Override(new Color(1f, 0.95f, 0.86f));
            color.postExposure.Override(0.15f);

            if (profile.TryGet(out Vignette vignette))
            {
                vignette.intensity.Override(0.36f);
            }

            EditorUtility.SetDirty(profile);
        }

        /// <summary>Возвращает требуемый компонент профиля постобработки.</summary>
        /// <param name="profile">Профиль постобработки сцены.</param>
        private static T Component<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T component))
            {
                component = profile.Add<T>();
                component.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(component, profile);
            }

            component.active = true;
            return component;
        }

        /// <summary>
        /// Чернильный контур добавляется в рендереры проекта; в сценах без <see cref="InkOutlineVolume"/> он не выполняется.
        /// </summary>
        private static void SetupRendererFeatures()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(OutlineShaderPath);
            var paper = AssetDatabase.LoadAssetAtPath<Texture2D>(PaperPath);
            foreach (string path in RendererPaths)
            {
                var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
                if (data == null)
                {
                    continue;
                }

                InkOutlineFeature feature = data.rendererFeatures.OfType<InkOutlineFeature>().FirstOrDefault();
                if (feature == null)
                {
                    feature = ScriptableObject.CreateInstance<InkOutlineFeature>();
                    feature.name = "InkOutline";
                    AssetDatabase.AddObjectToAsset(feature, data);
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);
                    var serialized = new SerializedObject(data);
                    SerializedProperty features = serialized.FindProperty("m_RendererFeatures");
                    SerializedProperty ids = serialized.FindProperty("m_RendererFeatureMap");
                    features.InsertArrayElementAtIndex(features.arraySize);
                    features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
                    ids.InsertArrayElementAtIndex(ids.arraySize);
                    ids.GetArrayElementAtIndex(ids.arraySize - 1).longValue = localId;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                var featureSerialized = new SerializedObject(feature);
                featureSerialized.FindProperty("shader").objectReferenceValue = shader;
                featureSerialized.FindProperty("paper").objectReferenceValue = paper;
                featureSerialized.ApplyModifiedPropertiesWithoutUndo();
                feature.SetActive(true);
                data.SetDirty();
                EditorUtility.SetDirty(feature);
                EditorUtility.SetDirty(data);
            }
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Ищет объект сцены по указанному пути.</summary>
        /// <param name="path">Путь к объекту или файлу.</param>
        private static Transform Find(string path)
        {
            int slash = path.IndexOf('/');
            string rootName = slash < 0 ? path : path.Substring(0, slash);
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name == rootName)
                {
                    return slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
                }
            }

            return null;
        }

        /// <summary>Создаёт отсутствующую папку проекта для материала или текстуры.</summary>
        /// <param name="folder">Путь к папке проекта.</param>
        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = System.IO.Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }
    }
}
