using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>Velocidades del submarino y cómo cambian con los mandos. No conoce los choques ni la posición.</summary>
    public struct VesselMotion
    {
        /// <summary>m/s. Positivo, adelante.</summary>
        public float Forward;

        /// <summary>Grados por segundo. Positivo, a la derecha.</summary>
        public float Turn;

        /// <summary>m/s. Positivo, hacia arriba.</summary>
        public float Vertical;

        /// <param name="power">Energía del movimiento, de 0 a 1. Solo afecta al avance y al retroceso.</param>
        public void Step(VesselControls controls, float deltaTime, VesselSettings settings, SpeedLevel speedLevel, float power)
        {
            Forward = StepForward(Forward, controls.Forward, power, speedLevel, deltaTime, settings.StopSpeed);
            Turn = StepKeepingSpeed(Turn, controls.Turn, settings.MaxTurnSpeed,
                settings.TurnAcceleration * deltaTime, settings.StopTurnSpeed);

            // La vertical sí frena sola: sin tecla, el objetivo es cero.
            Vertical = Mathf.MoveTowards(Vertical, TargetSpeed(controls.Vertical, settings.MaxVerticalSpeed),
                settings.VerticalAcceleration * deltaTime);
        }

        // La energía limita el máximo y la aceleración, nunca el frenado.
        static float StepForward(float speed, float control, float power, SpeedLevel level, float deltaTime, float stopSpeed)
        {
            var maxSpeed = level.MaxSpeed * power;
            var maxChange = level.Acceleration * deltaTime;

            // Con la tecla contraria frena, y lo que sobra del paso al llegar a cero ya acelera.
            if (speed * control < 0f)
            {
                var left = maxChange - Mathf.Abs(speed);
                return left <= 0f
                    ? Mathf.MoveTowards(speed, 0f, maxChange)
                    : TargetSpeed(control, Mathf.Min(maxSpeed, left * power));
            }

            // Si han bajado el máximo, frena solo, con tecla o sin ella.
            if (Mathf.Abs(speed) > maxSpeed)
            {
                return Mathf.MoveTowards(speed, TargetSpeed(speed, maxSpeed), maxChange);
            }

            return StepKeepingSpeed(speed, control, maxSpeed, maxChange * power, stopSpeed);
        }

        // Sin tecla conserva la velocidad, salvo por debajo del margen de parada.
        static float StepKeepingSpeed(float speed, float control, float maxSpeed, float maxChange, float stopSpeed)
        {
            if (control != 0f)
            {
                return Mathf.MoveTowards(speed, TargetSpeed(control, maxSpeed), maxChange);
            }

            return Mathf.Abs(speed) < stopSpeed ? 0f : speed;
        }

        // Con W y D a la vez, Input System da 0,7 en cada eje: el signo evita perder velocidad al girar.
        static float TargetSpeed(float control, float maxSpeed)
        {
            return control == 0f ? 0f : Mathf.Sign(control) * maxSpeed;
        }
    }
}
