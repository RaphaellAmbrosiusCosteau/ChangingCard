using System;
using UnityEngine;

namespace ChangingCard.Battle.EditorTools
{
    /// <summary>
    /// Рисует временные портреты карт в минималистичном стиле: крупный силуэт, простой чернильный контур,
    /// 4–5 цветов и лёгкая бумажная фактура. Это заглушки до финальных иллюстраций, а не готовый арт.
    /// Фон портрета задаёт стиль фракции (<see cref="Backdrop"/>): светлый ореол, тёмная чаща с туманом или полковое знамя.
    /// Координаты нормированы по высоте холста: y от 0 (низ) до 1 (верх), x от 0 до ширина/высота.
    /// </summary>
    internal static class PlaceholderPortraitPainter
    {
        /// <summary>Головной убор.</summary>
        public enum Hat
        {
            None, Helmet, PlumedHelmet, Kolpak, Skullcap, FurHat, TallKalpak, Cowboy, HardHat, Cap, Headscarf, Hood,
            Antlers, Wreath, Coif
        }

        /// <summary>Фон портрета.</summary>
        public enum Backdrop
        {
            /// <summary>Светлый ореол за головой.</summary>
            Halo,

            /// <summary>Тёмные стволы чащи и низкий туман.</summary>
            Forest,

            /// <summary>Потрёпанное знамя за спиной.</summary>
            Banner
        }

        /// <summary>Предмет в кадре.</summary>
        public enum Prop
        {
            None, Laptop, Magnifier, Wrench, Mug, Sword, Spear, RoundShield, TowerShield, Scroll, Saber, Dagger, Cards, Bottle, Staff, Gusli, Tray,
            Bow, Axe, Herbs, SkullStaff
        }

        /// <summary>Описание персонажа для рисования.</summary>
        public sealed class Look
        {
            public Color Background = new Color(0.85f, 0.80f, 0.68f);
            public Color Skin = new Color(0.93f, 0.78f, 0.62f);
            public Color Cloth = new Color(0.30f, 0.40f, 0.55f);
            public Color Accent = new Color(0.80f, 0.60f, 0.25f);
            public Color Hair = new Color(0.30f, 0.20f, 0.12f);
            public Hat Hat;
            public Prop Prop;
            public bool Beard;
            public bool BigBeard;
            public bool Moustache;
            public bool Glasses;
            public bool Headphones;
            public bool Tie;
            public bool Eyepatch;
            public bool Bald;
            public bool Long;
            public bool Smile;
            public float Width = 1f;
            public Backdrop Backdrop;
            public bool GlowEyes;
            public Color EyeColor = new Color(0.85f, 0.95f, 0.35f);
            public bool Fangs;
        }

        private static readonly Color Ink = new Color(0.16f, 0.10f, 0.07f);

        /// <summary>
        /// Рисует поясной портрет персонажа для карты.
        /// </summary>
        /// <param name="look">Параметры изображения персонажа.</param>
        /// <param name="width">Ширина геометрии или изображения.</param>
        /// <param name="height">Высота геометрии или изображения.</param>
        /// <param name="seed">Начальное значение генератора случайных чисел.</param>
        public static Texture2D PaintPortrait(Look look, int width, int height, int seed)
        {
            var canvas = new Canvas(width, height, look.Background);
            float cx = canvas.Aspect * 0.5f;
            DrawBackdrop(canvas, look, cx, seed);
            DrawFigure(canvas, look, cx, 0.58f, 1f);
            return canvas.ToTexture(seed);
        }

        /// <summary>
        /// Рисует ростовую фигуру (портрет босса за стойкой).
        /// </summary>
        /// <param name="look">Параметры изображения персонажа.</param>
        /// <param name="width">Ширина геометрии или изображения.</param>
        /// <param name="height">Высота геометрии или изображения.</param>
        /// <param name="seed">Начальное значение генератора случайных чисел.</param>
        public static Texture2D PaintStanding(Look look, int width, int height, int seed)
        {
            var canvas = new Canvas(width, height, look.Background);
            float cx = canvas.Aspect * 0.5f;
            canvas.Fill(Sdf.Box(cx, 0.45f, cx * 0.92f, 0.43f, 0.04f), Color.Lerp(look.Background, Color.black, 0.15f), Ink, 0.006f);
            DrawFigure(canvas, look, cx, 0.78f, 0.55f);
            return canvas.ToTexture(seed);
        }

        /// <summary>
        /// Рисует круглую плашку (стоимость, атака, здоровье) — белую, чтобы её можно было тонировать.
        /// </summary>
        /// <param name="size">Размер создаваемого объекта.</param>
        public static Texture2D PaintBadge(int size)
        {
            var canvas = new Canvas(size, size, new Color(1f, 1f, 1f, 0f));
            canvas.Fill(Sdf.Circle(0.5f, 0.5f, 0.44f), Color.white, new Color(0.25f, 0.18f, 0.12f, 1f), 0.08f);
            return canvas.ToTexture(-1);
        }

        /// <summary>Рисует фон и фактуру портрета.</summary>
        /// <param name="canvas">Холст вывода или растрового изображения.</param>
        /// <param name="look">Параметры изображения персонажа.</param>
        /// <param name="cx">Координата X центра фигуры.</param>
        /// <param name="seed">Начальное значение генератора случайных чисел.</param>
        private static void DrawBackdrop(Canvas canvas, Look look, float cx, int seed)
        {
            switch (look.Backdrop)
            {
                case Backdrop.Forest:
                {
                    // Стволы разной толщины и наклона, ближние темнее; туман у земли.
                    var random = new System.Random(seed);
                    Color far = Color.Lerp(look.Background, Color.black, 0.25f);
                    Color near = Color.Lerp(look.Background, Color.black, 0.5f);
                    for (int i = 0; i < 7; i++)
                    {
                        float x = (i + 0.5f) / 7f * canvas.Aspect + (float)(random.NextDouble() - 0.5) * 0.12f;
                        float lean = (float)(random.NextDouble() - 0.5) * 0.08f;
                        float r = 0.02f + (float)random.NextDouble() * 0.035f;
                        canvas.Fill(Sdf.Segment(x - lean, -0.1f, x + lean, 1.1f, r), i % 2 == 0 ? far : near, Color.clear, 0f);
                    }

                    canvas.Fill(Sdf.Ellipse(cx, 0.08f, canvas.Aspect * 0.75f, 0.16f), Color.Lerp(look.Background, Color.white, 0.18f), Color.clear, 0f);
                    break;
                }

                case Backdrop.Banner:
                {
                    // Полотнище с вырезом снизу и древко.
                    Color cloth = Color.Lerp(look.Accent, Color.black, 0.35f);
                    canvas.Fill(Sdf.Segment(cx - 0.26f, 0.0f, cx - 0.26f, 1.05f, 0.012f), new Color(0.40f, 0.28f, 0.18f), Ink, 0.006f);
                    canvas.Fill(Sdf.Subtract(Sdf.Box(cx, 0.66f, 0.25f, 0.34f, 0.01f), Sdf.Triangle(cx - 0.12f, 0.31f, cx + 0.12f, 0.31f, cx, 0.45f)), cloth, Ink, 0.008f);
                    canvas.Fill(Sdf.Box(cx, 0.93f, 0.25f, 0.025f, 0.004f), Color.Lerp(cloth, Color.white, 0.25f), Ink, 0.006f);
                    break;
                }

                default:
                    canvas.Fill(Sdf.Circle(cx, 0.62f, 0.36f), Color.Lerp(look.Background, Color.white, 0.25f), Color.clear, 0f);
                    break;
            }
        }

        /// <summary>Рисует силуэт персонажа портрета.</summary>
        /// <param name="canvas">Холст вывода или растрового изображения.</param>
        /// <param name="look">Параметры изображения персонажа.</param>
        /// <param name="cx">Координата X центра фигуры.</param>
        /// <param name="headY">Вертикальная координата головы на портрете.</param>
        /// <param name="scale">Масштаб объекта или эффекта.</param>
        private static void DrawFigure(Canvas canvas, Look look, float cx, float headY, float scale)
        {
            float s = scale;
            float headR = 0.16f * s;
            Color clothDark = Color.Lerp(look.Cloth, Ink, 0.35f);

            // Капюшон и длинные волосы — позади головы.
            if (look.Hat == Hat.Hood || look.Hat == Hat.Coif)
            {
                Color hood = look.Hat == Hat.Coif ? new Color(0.50f, 0.52f, 0.54f) : clothDark;
                canvas.Fill(Sdf.Ellipse(cx, headY + 0.01f * s, headR * 1.45f, headR * 1.5f), hood, Ink, 0.012f);
            }

            if (look.Long || look.Hat == Hat.Headscarf)
            {
                Color back = look.Hat == Hat.Headscarf ? look.Accent : look.Hair;
                canvas.Fill(Sdf.Box(cx, headY - 0.12f * s, headR * 1.15f, 0.16f * s, 0.06f * s), back, Ink, 0.012f);
            }

            // Плечи и шея.
            canvas.Fill(Sdf.Ellipse(cx, headY - 0.62f * s, 0.40f * s * look.Width, 0.42f * s), look.Cloth, Ink, 0.014f);
            canvas.Fill(Sdf.Box(cx, headY - 0.17f * s, 0.055f * s, 0.06f * s, 0.01f), Color.Lerp(look.Skin, Ink, 0.12f), Ink, 0.01f);
            canvas.Fill(Sdf.Triangle(cx - 0.07f * s, headY - 0.22f * s, cx + 0.07f * s, headY - 0.22f * s, cx, headY - 0.33f * s), look.Accent, Ink, 0.01f);
            if (look.Tie)
            {
                canvas.Fill(Sdf.Triangle(cx - 0.02f * s, headY - 0.24f * s, cx + 0.02f * s, headY - 0.24f * s, cx, headY - 0.45f * s), new Color(0.65f, 0.15f, 0.12f), Ink, 0.008f);
            }

            // Голова.
            canvas.Fill(Sdf.Circle(cx, headY, headR), look.Skin, Ink, 0.014f);
            if (!look.Bald && look.Hat != Hat.Headscarf && look.Hat != Hat.Hood && look.Hat != Hat.Coif)
            {
                canvas.Fill(Sdf.Subtract(Sdf.Circle(cx, headY + 0.03f * s, headR * 1.02f), Sdf.Box(cx, headY - 0.08f * s, headR * 1.2f, 0.1f * s, 0f)), look.Hair, Ink, 0.012f);
            }

            if (look.Hat == Hat.Headscarf || look.Hat == Hat.Coif)
            {
                Color frame = look.Hat == Hat.Coif ? new Color(0.62f, 0.64f, 0.66f) : look.Accent;
                canvas.Fill(Sdf.Subtract(Sdf.Circle(cx, headY + 0.02f * s, headR * 1.12f), Sdf.Ellipse(cx, headY - 0.02f * s, headR * 0.82f, headR * 0.9f)), frame, Ink, 0.012f);
            }

            // Борода и усы.
            if (look.Beard || look.BigBeard)
            {
                float beardH = look.BigBeard ? 0.15f : 0.09f;
                canvas.Fill(Sdf.Subtract(Sdf.Ellipse(cx, headY - 0.08f * s, headR * 0.95f, beardH * s), Sdf.Box(cx, headY + 0.04f * s, headR, 0.08f * s, 0f)), look.Hair, Ink, 0.012f);
            }

            // Лицо.
            float eyeY = headY + 0.01f * s;
            float eyeDx = 0.055f * s;
            if (look.GlowEyes)
            {
                // Светящиеся глаза нечисти.
                canvas.Fill(Sdf.Circle(cx - eyeDx, eyeY, 0.024f * s), look.EyeColor, Ink, 0.006f);
                canvas.Fill(Sdf.Circle(cx + eyeDx, eyeY, 0.024f * s), look.EyeColor, Ink, 0.006f);
            }
            else if (look.Eyepatch)
            {
                canvas.Fill(Sdf.Circle(cx - eyeDx, eyeY, 0.014f * s), Ink, Ink, 0f);
                canvas.Fill(Sdf.Circle(cx + eyeDx, eyeY, 0.03f * s), Ink, Ink, 0f);
                canvas.Fill(Sdf.Segment(cx - headR, headY + 0.07f * s, cx + headR, headY - 0.02f * s, 0.006f * s), Ink, Ink, 0f);
            }
            else
            {
                canvas.Fill(Sdf.Circle(cx - eyeDx, eyeY, 0.014f * s), Ink, Ink, 0f);
                canvas.Fill(Sdf.Circle(cx + eyeDx, eyeY, 0.014f * s), Ink, Ink, 0f);
            }

            canvas.Fill(Sdf.Segment(cx - eyeDx - 0.025f * s, eyeY + 0.035f * s, cx - eyeDx + 0.02f * s, eyeY + 0.04f * s, 0.005f * s), Ink, Ink, 0f);
            canvas.Fill(Sdf.Segment(cx + eyeDx - 0.02f * s, eyeY + 0.04f * s, cx + eyeDx + 0.025f * s, eyeY + 0.035f * s, 0.005f * s), Ink, Ink, 0f);
            if (!look.BigBeard)
            {
                float mouthY = headY - 0.075f * s;
                if (look.Smile)
                {
                    canvas.Fill(Sdf.Subtract(Sdf.Circle(cx, mouthY + 0.03f * s, 0.045f * s), Sdf.Circle(cx, mouthY + 0.045f * s, 0.045f * s)), Ink, Ink, 0f);
                }
                else
                {
                    canvas.Fill(Sdf.Segment(cx - 0.035f * s, mouthY, cx + 0.035f * s, mouthY, 0.005f * s), Ink, Ink, 0f);
                }

                if (look.Fangs)
                {
                    canvas.Fill(Sdf.Triangle(cx - 0.03f * s, mouthY, cx - 0.012f * s, mouthY, cx - 0.021f * s, mouthY - 0.03f * s), Color.white, Ink, 0.004f);
                    canvas.Fill(Sdf.Triangle(cx + 0.012f * s, mouthY, cx + 0.03f * s, mouthY, cx + 0.021f * s, mouthY - 0.03f * s), Color.white, Ink, 0.004f);
                }
            }

            if (look.Moustache)
            {
                canvas.Fill(Sdf.Segment(cx - 0.07f * s, headY - 0.06f * s, cx - 0.005f * s, headY - 0.045f * s, 0.012f * s), look.Hair, Ink, 0.006f);
                canvas.Fill(Sdf.Segment(cx + 0.005f * s, headY - 0.045f * s, cx + 0.07f * s, headY - 0.06f * s, 0.012f * s), look.Hair, Ink, 0.006f);
            }

            if (look.Glasses)
            {
                Color lens = new Color(0.85f, 0.92f, 0.95f);
                canvas.Fill(Sdf.Circle(cx - eyeDx, eyeY, 0.035f * s), lens, Ink, 0.01f);
                canvas.Fill(Sdf.Circle(cx + eyeDx, eyeY, 0.035f * s), lens, Ink, 0.01f);
                canvas.Fill(Sdf.Circle(cx - eyeDx, eyeY, 0.012f * s), Ink, Ink, 0f);
                canvas.Fill(Sdf.Circle(cx + eyeDx, eyeY, 0.012f * s), Ink, Ink, 0f);
                canvas.Fill(Sdf.Segment(cx - 0.02f * s, eyeY, cx + 0.02f * s, eyeY, 0.004f * s), Ink, Ink, 0f);
            }

            DrawHat(canvas, look, cx, headY, headR, s);

            if (look.Headphones)
            {
                canvas.Fill(Sdf.Subtract(Sdf.Circle(cx, headY + 0.01f * s, headR * 1.18f), Sdf.Circle(cx, headY + 0.01f * s, headR * 1.05f)), Ink, Ink, 0f);
                canvas.Fill(Sdf.Box(cx - headR * 1.1f, headY - 0.01f * s, 0.03f * s, 0.05f * s, 0.015f * s), look.Accent, Ink, 0.01f);
                canvas.Fill(Sdf.Box(cx + headR * 1.1f, headY - 0.01f * s, 0.03f * s, 0.05f * s, 0.015f * s), look.Accent, Ink, 0.01f);
            }

            DrawProp(canvas, look, cx, headY, s);
        }

        /// <summary>Рисует головной убор в координатах головы персонажа.</summary>
        /// <param name="canvas">Холст вывода или растрового изображения.</param>
        /// <param name="look">Параметры изображения персонажа.</param>
        /// <param name="cx">Координата X центра фигуры.</param>
        /// <param name="headY">Вертикальная координата головы на портрете.</param>
        /// <param name="headR">Опорный радиус головы на портрете.</param>
        /// <param name="s">Масштаб деталей фигуры.</param>
        private static void DrawHat(Canvas canvas, Look look, float cx, float headY, float headR, float s)
        {
            Color metal = new Color(0.72f, 0.72f, 0.70f);
            switch (look.Hat)
            {
                case Hat.Helmet:
                case Hat.PlumedHelmet:
                    canvas.Fill(Sdf.Union(Sdf.Triangle(cx - headR * 1.05f, headY + 0.08f * s, cx + headR * 1.05f, headY + 0.08f * s, cx, headY + 0.34f * s),
                                          Sdf.Subtract(Sdf.Circle(cx, headY + 0.04f * s, headR * 1.05f), Sdf.Box(cx, headY - 0.07f * s, headR * 1.3f, 0.12f * s, 0f))), metal, Ink, 0.014f);
                    canvas.Fill(Sdf.Box(cx, headY + 0.065f * s, headR * 1.1f, 0.02f * s, 0.006f), look.Accent, Ink, 0.01f);
                    canvas.Fill(Sdf.Box(cx, headY + 0.005f * s, 0.01f * s, 0.05f * s, 0.004f), metal, Ink, 0.007f);
                    if (look.Hat == Hat.PlumedHelmet)
                    {
                        canvas.Fill(Sdf.Ellipse(cx + 0.05f * s, headY + 0.38f * s, 0.05f * s, 0.09f * s), new Color(0.75f, 0.18f, 0.14f), Ink, 0.01f);
                    }

                    break;
                case Hat.Kolpak:
                    canvas.Fill(Sdf.Triangle(cx - headR * 1.0f, headY + 0.08f * s, cx + headR * 1.0f, headY + 0.08f * s, cx + headR * 0.6f, headY + 0.33f * s), look.Accent, Ink, 0.012f);
                    canvas.Fill(Sdf.Box(cx, headY + 0.08f * s, headR * 1.08f, 0.03f * s, 0.01f), Color.Lerp(look.Accent, Color.white, 0.4f), Ink, 0.01f);
                    break;
                case Hat.Skullcap:
                    canvas.Fill(Sdf.Subtract(Sdf.Ellipse(cx, headY + 0.1f * s, headR * 0.98f, 0.11f * s), Sdf.Box(cx, headY + 0.02f * s, headR * 1.1f, 0.06f * s, 0f)), look.Accent, Ink, 0.012f);
                    canvas.Fill(Sdf.Box(cx, headY + 0.14f * s, 0.02f * s, 0.02f * s, 0.002f), Color.white, Ink, 0.006f);
                    canvas.Fill(Sdf.Box(cx - 0.07f * s, headY + 0.13f * s, 0.015f * s, 0.015f * s, 0.002f), Color.white, Ink, 0.006f);
                    canvas.Fill(Sdf.Box(cx + 0.07f * s, headY + 0.13f * s, 0.015f * s, 0.015f * s, 0.002f), Color.white, Ink, 0.006f);
                    break;
                case Hat.FurHat:
                    canvas.Fill(Sdf.Box(cx, headY + 0.17f * s, headR * 0.95f, 0.08f * s, 0.05f * s), look.Accent, Ink, 0.012f);
                    canvas.Fill(Sdf.Box(cx, headY + 0.09f * s, headR * 1.2f, 0.05f * s, 0.05f * s), new Color(0.45f, 0.32f, 0.22f), Ink, 0.012f);
                    break;
                case Hat.TallKalpak:
                    canvas.Fill(Sdf.Triangle(cx - headR * 0.95f, headY + 0.08f * s, cx + headR * 0.95f, headY + 0.08f * s, cx, headY + 0.42f * s), new Color(0.92f, 0.90f, 0.84f), Ink, 0.012f);
                    canvas.Fill(Sdf.Box(cx, headY + 0.09f * s, headR * 1.15f, 0.03f * s, 0.01f), look.Accent, Ink, 0.01f);
                    break;
                case Hat.Cowboy:
                    canvas.Fill(Sdf.Ellipse(cx, headY + 0.1f * s, headR * 1.9f, 0.035f * s), look.Accent, Ink, 0.012f);
                    canvas.Fill(Sdf.Box(cx, headY + 0.18f * s, headR * 0.9f, 0.09f * s, 0.04f * s), look.Accent, Ink, 0.012f);
                    canvas.Fill(Sdf.Box(cx, headY + 0.12f * s, headR * 0.92f, 0.015f * s, 0f), Ink, Ink, 0f);
                    break;
                case Hat.HardHat:
                    canvas.Fill(Sdf.Subtract(Sdf.Circle(cx, headY + 0.07f * s, headR * 1.05f), Sdf.Box(cx, headY - 0.02f * s, headR * 1.2f, 0.08f * s, 0f)), new Color(0.95f, 0.78f, 0.15f), Ink, 0.012f);
                    canvas.Fill(Sdf.Box(cx, headY + 0.065f * s, headR * 1.3f, 0.016f * s, 0.006f), new Color(0.95f, 0.78f, 0.15f), Ink, 0.01f);
                    break;
                case Hat.Cap:
                    canvas.Fill(Sdf.Subtract(Sdf.Circle(cx, headY + 0.06f * s, headR * 1.02f), Sdf.Box(cx, headY - 0.03f * s, headR * 1.2f, 0.08f * s, 0f)), look.Accent, Ink, 0.012f);
                    canvas.Fill(Sdf.Ellipse(cx + headR * 0.7f, headY + 0.055f * s, headR * 0.7f, 0.02f * s), look.Accent, Ink, 0.01f);
                    break;
                case Hat.Antlers:
                {
                    Color bone = new Color(0.62f, 0.52f, 0.38f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float bx = cx + side * 0.08f * s;
                        float tx = cx + side * 0.24f * s;
                        canvas.Fill(Sdf.Segment(bx, headY + 0.12f * s, tx, headY + 0.38f * s, 0.016f * s), bone, Ink, 0.008f);
                        canvas.Fill(Sdf.Segment(cx + side * 0.15f * s, headY + 0.24f * s, cx + side * 0.27f * s, headY + 0.26f * s, 0.012f * s), bone, Ink, 0.008f);
                        canvas.Fill(Sdf.Segment(cx + side * 0.19f * s, headY + 0.31f * s, cx + side * 0.16f * s, headY + 0.42f * s, 0.011f * s), bone, Ink, 0.008f);
                    }

                    break;
                }

                case Hat.Wreath:
                    for (int i = 0; i < 9; i++)
                    {
                        float angle = Mathf.Lerp(0.15f, Mathf.PI - 0.15f, i / 8f);
                        float lx = cx + Mathf.Cos(angle) * headR * 1.02f;
                        float ly = headY + 0.03f * s + Mathf.Sin(angle) * headR * 0.85f;
                        canvas.Fill(Sdf.Ellipse(lx, ly, 0.03f * s, 0.022f * s), i % 3 == 1 ? look.Accent : new Color(0.30f, 0.45f, 0.22f), Ink, 0.006f);
                    }

                    break;
            }
        }

        /// <summary>Рисует предмет персонажа поверх его силуэта.</summary>
        /// <param name="canvas">Холст вывода или растрового изображения.</param>
        /// <param name="look">Параметры изображения персонажа.</param>
        /// <param name="cx">Координата X центра фигуры.</param>
        /// <param name="headY">Вертикальная координата головы на портрете.</param>
        /// <param name="s">Масштаб деталей фигуры.</param>
        private static void DrawProp(Canvas canvas, Look look, float cx, float headY, float s)
        {
            float px = cx + 0.27f * s;
            float py = headY - 0.40f * s;
            Color wood = new Color(0.55f, 0.36f, 0.20f);
            Color steel = new Color(0.80f, 0.82f, 0.84f);
            switch (look.Prop)
            {
                case Prop.Laptop:
                    canvas.Fill(Sdf.Box(cx, headY - 0.42f * s, 0.20f * s, 0.10f * s, 0.01f), new Color(0.35f, 0.37f, 0.40f), Ink, 0.012f);
                    canvas.Fill(Sdf.Circle(cx, headY - 0.42f * s, 0.025f * s), Color.white, Ink, 0f);
                    break;
                case Prop.Magnifier:
                    canvas.Fill(Sdf.Segment(px + 0.03f * s, py - 0.12f * s, px - 0.02f * s, py - 0.02f * s, 0.018f * s), wood, Ink, 0.01f);
                    canvas.Fill(Sdf.Circle(px - 0.04f * s, py + 0.05f * s, 0.075f * s), new Color(0.80f, 0.92f, 0.95f), Ink, 0.016f);
                    canvas.Fill(Sdf.Circle(px - 0.04f * s, py + 0.05f * s, 0.018f * s), new Color(0.15f, 0.55f, 0.15f), Ink, 0.006f);
                    break;
                case Prop.Wrench:
                    canvas.Fill(Sdf.Segment(px, py - 0.12f * s, px - 0.04f * s, py + 0.08f * s, 0.022f * s), steel, Ink, 0.01f);
                    canvas.Fill(Sdf.Subtract(Sdf.Circle(px - 0.045f * s, py + 0.11f * s, 0.05f * s), Sdf.Box(px - 0.045f * s, py + 0.15f * s, 0.022f * s, 0.04f * s, 0f)), steel, Ink, 0.01f);
                    break;
                case Prop.Mug:
                    canvas.Fill(Sdf.Box(px, py, 0.05f * s, 0.06f * s, 0.01f), Color.white, Ink, 0.012f);
                    canvas.Fill(Sdf.Subtract(Sdf.Circle(px + 0.06f * s, py, 0.03f * s), Sdf.Circle(px + 0.06f * s, py, 0.015f * s)), Color.white, Ink, 0.008f);
                    break;
                case Prop.Sword:
                case Prop.Saber:
                    canvas.Fill(Sdf.Segment(px, py - 0.12f * s, px + (look.Prop == Prop.Saber ? 0.06f : 0f) * s, py + 0.32f * s, 0.016f * s), steel, Ink, 0.01f);
                    canvas.Fill(Sdf.Box(px, py - 0.08f * s, 0.06f * s, 0.012f * s, 0.004f), look.Accent, Ink, 0.008f);
                    break;
                case Prop.Spear:
                case Prop.Staff:
                    canvas.Fill(Sdf.Segment(px, py - 0.2f * s, px, py + 0.5f * s, 0.012f * s), wood, Ink, 0.008f);
                    if (look.Prop == Prop.Spear)
                    {
                        canvas.Fill(Sdf.Triangle(px - 0.03f * s, py + 0.48f * s, px + 0.03f * s, py + 0.48f * s, px, py + 0.6f * s), steel, Ink, 0.008f);
                    }

                    break;
                case Prop.RoundShield:
                    canvas.Fill(Sdf.Circle(cx - 0.25f * s, headY - 0.45f * s, 0.17f * s), new Color(0.65f, 0.18f, 0.14f), Ink, 0.016f);
                    canvas.Fill(Sdf.Circle(cx - 0.25f * s, headY - 0.45f * s, 0.04f * s), new Color(0.85f, 0.70f, 0.30f), Ink, 0.01f);
                    break;
                case Prop.TowerShield:
                    canvas.Fill(Sdf.Box(cx, headY - 0.48f * s, 0.2f * s, 0.2f * s, 0.06f * s), new Color(0.62f, 0.20f, 0.15f), Ink, 0.016f);
                    canvas.Fill(Sdf.Box(cx, headY - 0.48f * s, 0.025f * s, 0.18f * s, 0.005f), new Color(0.85f, 0.70f, 0.30f), Ink, 0.008f);
                    canvas.Fill(Sdf.Box(cx, headY - 0.48f * s, 0.18f * s, 0.025f * s, 0.005f), new Color(0.85f, 0.70f, 0.30f), Ink, 0.008f);
                    break;
                case Prop.Scroll:
                    canvas.Fill(Sdf.Box(px - 0.03f * s, py, 0.09f * s, 0.06f * s, 0.01f), new Color(0.95f, 0.90f, 0.75f), Ink, 0.01f);
                    canvas.Fill(Sdf.Segment(px - 0.09f * s, py + 0.01f * s, px + 0.03f * s, py - 0.02f * s, 0.004f * s), new Color(0.65f, 0.2f, 0.15f), Ink, 0f);
                    break;
                case Prop.Dagger:
                    canvas.Fill(Sdf.Triangle(px - 0.02f * s, py, px + 0.02f * s, py, px, py + 0.2f * s), steel, Ink, 0.008f);
                    canvas.Fill(Sdf.Box(px, py - 0.03f * s, 0.012f * s, 0.035f * s, 0.004f), wood, Ink, 0.006f);
                    break;
                case Prop.Cards:
                    for (int i = 0; i < 3; i++)
                    {
                        float a = (i - 1) * 0.06f;
                        canvas.Fill(Sdf.Box(px + a * s, py + Mathf.Abs(i - 1) * -0.01f * s, 0.04f * s, 0.06f * s, 0.006f), Color.white, Ink, 0.008f);
                    }

                    canvas.Fill(Sdf.Circle(px, py, 0.015f * s), new Color(0.75f, 0.15f, 0.12f), Ink, 0f);
                    break;
                case Prop.Bottle:
                    canvas.Fill(Sdf.Box(px, py, 0.04f * s, 0.08f * s, 0.015f), new Color(0.35f, 0.50f, 0.25f), Ink, 0.01f);
                    canvas.Fill(Sdf.Box(px, py + 0.11f * s, 0.015f * s, 0.04f * s, 0.004f), new Color(0.35f, 0.50f, 0.25f), Ink, 0.008f);
                    break;
                case Prop.Gusli:
                    canvas.Fill(Sdf.Triangle(cx - 0.22f * s, headY - 0.55f * s, cx + 0.05f * s, headY - 0.55f * s, cx - 0.22f * s, headY - 0.35f * s), wood, Ink, 0.012f);
                    break;
                case Prop.Bow:
                    canvas.Fill(Sdf.Subtract(Sdf.Circle(px - 0.05f * s, py + 0.12f * s, 0.26f * s), Sdf.Circle(px - 0.10f * s, py + 0.12f * s, 0.25f * s)), wood, Ink, 0.008f);
                    canvas.Fill(Sdf.Segment(px + 0.07f * s, py - 0.10f * s, px + 0.07f * s, py + 0.34f * s, 0.003f * s), new Color(0.90f, 0.88f, 0.80f), Ink, 0f);
                    break;
                case Prop.Axe:
                    canvas.Fill(Sdf.Segment(px, py - 0.15f * s, px, py + 0.30f * s, 0.013f * s), wood, Ink, 0.008f);
                    canvas.Fill(Sdf.Subtract(Sdf.Ellipse(px + 0.06f * s, py + 0.24f * s, 0.07f * s, 0.09f * s), Sdf.Box(px - 0.04f * s, py + 0.24f * s, 0.05f * s, 0.12f * s, 0f)), steel, Ink, 0.01f);
                    break;
                case Prop.Herbs:
                    for (int i = 0; i < 4; i++)
                    {
                        float tip = (i - 1.5f) * 0.03f;
                        canvas.Fill(Sdf.Segment(px, py - 0.06f * s, px + tip * s, py + 0.12f * s, 0.006f * s), new Color(0.32f, 0.48f, 0.22f), Ink, 0.004f);
                        canvas.Fill(Sdf.Circle(px + tip * s, py + 0.13f * s, 0.02f * s), i % 2 == 0 ? new Color(0.55f, 0.30f, 0.55f) : new Color(0.85f, 0.80f, 0.40f), Ink, 0.004f);
                    }

                    canvas.Fill(Sdf.Box(px, py - 0.03f * s, 0.02f * s, 0.012f * s, 0.003f), look.Accent, Ink, 0.004f);
                    break;
                case Prop.SkullStaff:
                    canvas.Fill(Sdf.Segment(px, py - 0.2f * s, px, py + 0.42f * s, 0.012f * s), wood, Ink, 0.008f);
                    canvas.Fill(Sdf.Circle(px, py + 0.48f * s, 0.05f * s), new Color(0.90f, 0.87f, 0.78f), Ink, 0.008f);
                    canvas.Fill(Sdf.Circle(px - 0.018f * s, py + 0.49f * s, 0.012f * s), Ink, Ink, 0f);
                    canvas.Fill(Sdf.Circle(px + 0.018f * s, py + 0.49f * s, 0.012f * s), Ink, Ink, 0f);
                    break;
                case Prop.Tray:
                    canvas.Fill(Sdf.Ellipse(px - 0.03f * s, py + 0.04f * s, 0.12f * s, 0.025f * s), steel, Ink, 0.01f);
                    canvas.Fill(Sdf.Box(px - 0.06f * s, py + 0.09f * s, 0.02f * s, 0.035f * s, 0.004f), new Color(0.75f, 0.55f, 0.2f), Ink, 0.006f);
                    canvas.Fill(Sdf.Box(px, py + 0.09f * s, 0.02f * s, 0.035f * s, 0.004f), new Color(0.75f, 0.55f, 0.2f), Ink, 0.006f);
                    break;
            }
        }

        /// <summary>
        /// Растровый холст с заливкой фигур по функциям расстояния и сглаживанием краёв.
        /// </summary>
        private sealed class Canvas
        {
            private readonly int width;
            private readonly int height;
            private readonly Color[] pixels;

            /// <summary>Выделяет буфер изображения и заполняет его фоном.</summary>
            /// <param name="width">Ширина геометрии или изображения.</param>
            /// <param name="height">Высота геометрии или изображения.</param>
            /// <param name="background">Фоновый цвет или фон изображения.</param>
            public Canvas(int width, int height, Color background)
            {
                this.width = width;
                this.height = height;
                pixels = new Color[width * height];
                for (int i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = background;
                }
            }

            public float Aspect => width / (float)height;

            /// <summary>Смешивает заливку и обводку фигуры по знаковому расстоянию.</summary>
            /// <param name="sdf">Функция знакового расстояния до контура фигуры.</param>
            /// <param name="fill">Цвет заливки фигуры.</param>
            /// <param name="ink">Цвет обводки или стилизованный материал.</param>
            /// <param name="inkWidth">Толщина обводки фигуры.</param>
            public void Fill(Func<float, float, float> sdf, Color fill, Color ink, float inkWidth)
            {
                float pixel = 1f / height;
                float aa = pixel * 1.2f;
                for (int y = 0; y < height; y++)
                {
                    float v = (y + 0.5f) * pixel;
                    for (int x = 0; x < width; x++)
                    {
                        float u = (x + 0.5f) * pixel;
                        float d = sdf(u, v);
                        if (d > inkWidth + aa * 2f)
                        {
                            continue;
                        }

                        int index = y * width + x;
                        Color color = pixels[index];
                        float fillAlpha = Mathf.Clamp01(0.5f - d / aa) * fill.a;
                        color = Color.Lerp(color, new Color(fill.r, fill.g, fill.b, Mathf.Max(color.a, fill.a)), fillAlpha);
                        if (inkWidth > 0f)
                        {
                            float inkAlpha = Mathf.Clamp01(0.5f - (Mathf.Abs(d) - inkWidth * 0.5f) / aa) * ink.a;
                            color = Color.Lerp(color, new Color(ink.r, ink.g, ink.b, Mathf.Max(color.a, ink.a)), inkAlpha);
                        }

                        pixels[index] = color;
                    }
                }
            }

            /// <summary>Собирает текстуру с процедурной фактурой из пикселей холста.</summary>
            /// <param name="seed">Начальное значение генератора случайных чисел.</param>
            public Texture2D ToTexture(int seed)
            {
                if (seed >= 0)
                {
                    var random = new System.Random(seed);
                    float offsetX = (float)random.NextDouble() * 100f;
                    float offsetY = (float)random.NextDouble() * 100f;
                    for (int y = 0; y < height; y++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            float grain = Mathf.PerlinNoise(offsetX + x * 0.08f, offsetY + y * 0.08f) * 0.08f
                                          + Mathf.PerlinNoise(offsetX + x * 0.6f, offsetY + y * 0.6f) * 0.04f - 0.06f;
                            Color color = pixels[y * width + x];
                            pixels[y * width + x] = new Color(Mathf.Clamp01(color.r + grain), Mathf.Clamp01(color.g + grain), Mathf.Clamp01(color.b + grain * 0.8f), color.a);
                        }
                    }
                }

                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.SetPixels(pixels);
                texture.Apply();
                return texture;
            }
        }

        /// <summary>
        /// Функции расстояния до простых фигур (отрицательные внутри фигуры).
        /// </summary>
        private static class Sdf
        {
            /// <summary>Строит функцию знакового расстояния до окружности.</summary>
            /// <param name="cx">Координата X центра фигуры.</param>
            /// <param name="cy">Координата Y центра фигуры.</param>
            /// <param name="r">Радиус окружности.</param>
            public static Func<float, float, float> Circle(float cx, float cy, float r)
            {
                return (x, y) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
            }

            /// <summary>Строит функцию знакового расстояния до эллипса.</summary>
            /// <param name="cx">Координата X центра фигуры.</param>
            /// <param name="cy">Координата Y центра фигуры.</param>
            /// <param name="rx">Радиус эллипса по оси X.</param>
            /// <param name="ry">Радиус эллипса по оси Y.</param>
            public static Func<float, float, float> Ellipse(float cx, float cy, float rx, float ry)
            {
                return (x, y) =>
                {
                    float nx = (x - cx) / rx;
                    float ny = (y - cy) / ry;
                    return (Mathf.Sqrt(nx * nx + ny * ny) - 1f) * Mathf.Min(rx, ry);
                };
            }

            /// <summary>Строит функцию знакового расстояния до скруглённого прямоугольника.</summary>
            /// <param name="cx">Координата X центра фигуры.</param>
            /// <param name="cy">Координата Y центра фигуры.</param>
            /// <param name="hx">Половина ширины прямоугольника.</param>
            /// <param name="hy">Половина высоты прямоугольника.</param>
            /// <param name="radius">Радиус скругления или размер области влияния.</param>
            public static Func<float, float, float> Box(float cx, float cy, float hx, float hy, float radius)
            {
                return (x, y) =>
                {
                    float dx = Mathf.Abs(x - cx) - hx + radius;
                    float dy = Mathf.Abs(y - cy) - hy + radius;
                    float outside = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude;
                    return outside + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
                };
            }

            /// <summary>Строит функцию знакового расстояния до отрезка заданной толщины.</summary>
            /// <param name="ax">Координата X начала отрезка.</param>
            /// <param name="ay">Координата Y начала отрезка.</param>
            /// <param name="bx">Координата X конца отрезка.</param>
            /// <param name="by">Координата Y конца отрезка.</param>
            /// <param name="radius">Радиус скругления или размер области влияния.</param>
            public static Func<float, float, float> Segment(float ax, float ay, float bx, float by, float radius)
            {
                return (x, y) =>
                {
                    var pa = new Vector2(x - ax, y - ay);
                    var ba = new Vector2(bx - ax, by - ay);
                    float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-6f, Vector2.Dot(ba, ba)));
                    return (pa - ba * h).magnitude - radius;
                };
            }

            /// <summary>Строит функцию знакового расстояния до треугольника.</summary>
            /// <param name="x0">Координата X первой вершины.</param>
            /// <param name="y0">Координата Y первой вершины.</param>
            /// <param name="x1">Координата X второй вершины.</param>
            /// <param name="y1">Координата Y второй вершины.</param>
            /// <param name="x2">Координата X третьей вершины.</param>
            /// <param name="y2">Координата Y третьей вершины.</param>
            public static Func<float, float, float> Triangle(float x0, float y0, float x1, float y1, float x2, float y2)
            {
                return (x, y) =>
                {
                    var p = new Vector2(x, y);
                    var a = new Vector2(x0, y0);
                    var b = new Vector2(x1, y1);
                    var c = new Vector2(x2, y2);
                    float d = Mathf.Min(SegmentDistance(p, a, b), Mathf.Min(SegmentDistance(p, b, c), SegmentDistance(p, c, a)));
                    bool inside = SameSide(p, a, b, c) && SameSide(p, b, c, a) && SameSide(p, c, a, b);
                    return inside ? -d : d;
                };
            }

            /// <summary>Объединяет области двух функций знакового расстояния.</summary>
            /// <param name="a">Первая точка, величина или фигура операции.</param>
            /// <param name="b">Вторая точка, величина или фигура операции.</param>
            public static Func<float, float, float> Union(Func<float, float, float> a, Func<float, float, float> b)
            {
                return (x, y) => Mathf.Min(a(x, y), b(x, y));
            }

            /// <summary>Вычитает вторую область из первой.</summary>
            /// <param name="a">Первая точка, величина или фигура операции.</param>
            /// <param name="b">Вторая точка, величина или фигура операции.</param>
            public static Func<float, float, float> Subtract(Func<float, float, float> a, Func<float, float, float> b)
            {
                return (x, y) => Mathf.Max(a(x, y), -b(x, y));
            }

            /// <summary>Вычисляет расстояние от точки до ближайшей точки отрезка.</summary>
            /// <param name="p">Проверяемая точка.</param>
            /// <param name="a">Первая точка, величина или фигура операции.</param>
            /// <param name="b">Вторая точка, величина или фигура операции.</param>
            private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
            {
                Vector2 pa = p - a;
                Vector2 ba = b - a;
                float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-6f, Vector2.Dot(ba, ba)));
                return (pa - ba * h).magnitude;
            }

            /// <summary>Проверяет, лежат ли две точки по одну сторону прямой.</summary>
            /// <param name="p">Проверяемая точка.</param>
            /// <param name="a">Первая точка, величина или фигура операции.</param>
            /// <param name="b">Вторая точка, величина или фигура операции.</param>
            /// <param name="c">Третья точка геометрической проверки.</param>
            private static bool SameSide(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
            {
                float cross1 = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
                float cross2 = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                return cross1 * cross2 >= 0f;
            }
        }
    }
}
