using System;

namespace Ahenk.Services.Audio
{
    internal sealed class BeatPulse
    {
        double background, previous, pulse, cooldown;
        bool initialized;

        public void Reset() { initialized = false; }

        public double Update(double peak, double seconds, double sensitivity)
        {
            if (!initialized || seconds > 0.5)
            {
                background = previous = peak;
                pulse = cooldown = 0;
                initialized = true;
                return 0;
            }

            cooldown -= seconds;
            pulse *= Math.Exp(-seconds / 0.14);
            double threshold = (0.012 + background * 0.16) * (1.6 - sensitivity);

            if (cooldown <= 0 && peak - previous > threshold && peak - background > threshold)
            {
                pulse = 1;
                cooldown = 0.16;
            }

            previous = peak;
            background += (peak - background) * (1 - Math.Exp(-seconds / 0.28));
            return pulse;
        }
    }
}
