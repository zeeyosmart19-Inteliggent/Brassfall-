namespace Brassfall.Core
{
    /// <summary>Decides how much of the full picture size a frame may use, so that the game stays at 60 frames a second. Knows nothing about Unity, so it can be tested directly.</summary>
    public sealed class FrameBudget
    {
        /// <summary>One frame at 60 a second, the smallest share of the full size, and how many frames are judged together.</summary>
        public const float Frame = 1000f / 60f, Least = 0.72f; public const int Window = 30;
        const float Down = 0.07f, Up = 0.02f; const int Rest = 60, Forget = 120;
        /// <summary>1 is the full size of the chosen preset.</summary>
        public float Share { get; private set; } = 1f;
        /// <summary>Trimming did not help, so the full size came back for a while.</summary>
        public bool GaveUp => resting > 0;
        float graphics, ceiling = 1f; int frames, timed, late, atLeast, resting, calm, sinceCeiling; bool rose;

        /// <param name="interval">Milliseconds since the last frame.</param><param name="gpu">Milliseconds the graphics chip needed, 0 if unknown.</param>
        /// <returns>True when Share changed.</returns>
        public bool Add(float interval, float gpu)
        {
            if (interval > 250f) { Clear(); return false; } // loading or a paused window says nothing about speed
            frames++; if (interval > Frame * 1.4f) late++; if (gpu > 0f) { graphics += gpu; timed++; } if (frames < Window) return false;
            float mean = timed > 0 ? graphics / timed : 0f; bool often = late > Window / 10, known = timed > 0; Clear(); return Judge(mean, often, known);
        }
        void Clear() { frames = timed = late = 0; graphics = 0f; }

        bool Judge(float mean, bool often, bool known)
        {
            float was = Share; if (ceiling < 1f && ++sinceCeiling > Forget) { ceiling = 1f; sinceCeiling = 0; } if (resting > 0) { resting--; return false; }
            bool graphicsBound = !known || mean > Frame * 0.6f, slow = often && graphicsBound || mean > Frame * 0.92f;
            if (slow)
            {
                calm = 0; if (rose) { ceiling = Share - Up; sinceCeiling = 0; rose = false; } // the last bit of sharpness was too much
                if (Share > Least) { Share = System.Math.Max(Least, Share - Down); atLeast = 0; }
                else if (often && ++atLeast >= 6) { Share = 1f; ceiling = 1f; resting = Rest; atLeast = 0; } // still slow at the smallest size: something else holds it back
            }
            else
            {
                atLeast = 0; calm++; if (calm > 6) rose = false; if (Share < ceiling && calm >= 3 && (known ? mean < Frame * 0.75f : calm >= 8)) { Share = System.Math.Min(ceiling, Share + Up); rose = true; calm = 0; }
            }
            return Share != was;
        }
    }
}
