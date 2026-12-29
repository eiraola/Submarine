namespace Submarine.Piloting
{
    /// <summary>Cuándo golpea la presión. Salir un momento del exceso no reinicia la cuenta: hace falta quedarse fuera un intervalo entero.</summary>
    public struct PressureClock
    {
        // Segundos con exceso desde el último golpe, y seguidos sin él.
        float pressed, calm;

        /// <param name="excess">Metros por debajo del límite.</param>
        /// <returns>Cierto si en este paso toca golpe.</returns>
        public bool Step(float excess, float deltaTime, DamageSettings settings)
        {
            if (!DamageRules.IsPressed(excess, settings))
            {
                calm += deltaTime;
                if (calm >= settings.PressureInterval)
                {
                    pressed = 0f;
                }

                return false;
            }

            calm = 0f;
            pressed += deltaTime;
            if (pressed < settings.PressureInterval)
            {
                return false;
            }

            pressed -= settings.PressureInterval;
            return true;
        }

        /// <summary>Segundos con exceso que faltan para el golpe.</summary>
        public float SecondsLeft(DamageSettings settings) => settings.PressureInterval - pressed;
    }
}
