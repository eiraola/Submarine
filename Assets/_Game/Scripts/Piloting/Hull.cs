using System;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>
    /// La vida del casco y sus averías. El anfitrión agrupa los golpes en choques y cuenta los de la presión. Las averías bajan la energía disponible.
    /// </summary>
    public sealed class Hull : NetworkBehaviour
    {
        const int SiteCount = 3;
        const int NoSite = -1;

        // Parte de un paso que se junta antes de enviarla. Con 2 s por paso, cada 0,1 s.
        const float SharedProgress = 0.049f;

        [SerializeField] Vessel vessel;
        [SerializeField] DamageSettings settings;

        readonly NetworkVariable<float> life = new NetworkVariable<float>();

        // En hora del servidor. 0, sin exceso.
        readonly NetworkVariable<double> nextPressureHit = new NetworkVariable<double>();

        // Siempre tres, uno por sitio.
        NetworkList<Fault> faults;

        // Solo en el anfitrión. El choque en curso: cuándo empezó, los escudos y la tirada de entonces, lo que ha quitado y
        // dónde ha abierto avería.
        readonly System.Random random = new System.Random();
        float crashTime = float.NegativeInfinity;
        float crashShields;
        double crashRoll;
        float crashLoss;
        int crashSite;

        // Solo en el anfitrión.
        PressureClock pressure;

        // En este equipo. Ya se ha avisado y aún no se ha subido lo bastante.
        bool isNearLimit;

        // Solo en el anfitrión. Lo que ha avanzado cada sitio y aún no está en faults.
        readonly float[] unshared = new float[SiteCount];

        /// <summary>Solo en el anfitrión. La vida ha llegado a cero.</summary>
        public event Action Destroyed;

        /// <summary>Solo en el anfitrión. Con su nivel; otra vez si el mismo choque la agrava.</summary>
        public event Action<int> FaultOpened;

        /// <summary>Solo en el anfitrión. Vida que ha quitado la presión.</summary>
        public event Action<float> PressureStruck;

        /// <summary>En todos los equipos, sin red. El casco se acerca a su límite de profundidad.</summary>
        public event Action LimitNeared;

        /// <summary>En todos los equipos. Vida perdida.</summary>
        public event Action<float> Struck;

        public DamageSettings Settings => settings;
        public float Life => life.Value;

        /// <summary>Lo que falta para el próximo golpe de la presión. Null sin exceso.</summary>
        // El reloj de un cliente va un poco por detrás: sin el tope empezaría en 16.
        public float? PressureSecondsLeft => nextPressureHit.Value == 0.0
            ? null
            : Mathf.Clamp((float)(nextPressureHit.Value - NetworkManager.ServerTime.Time), 0f, settings.PressureInterval);

        /// <summary>Desde aquí se avisa del límite.</summary>
        public bool IsNearLimit => vessel.Depth >= vessel.MaxDepth - settings.LimitWarning;

        /// <summary>Sitios de avería, con ella o sin ella. 0 hasta que llegan los datos.</summary>
        public int FaultCount => faults.Count;

        public Fault FaultAt(int site) => faults[site];

        void Awake() => faults = new NetworkList<Fault>();

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                return;
            }

            life.Value = settings.MaxHull;
            for (var i = 0; i < SiteCount; i++)
            {
                faults.Add(default);
            }

            vessel.Hit += OnHit;
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                vessel.Hit -= OnHit;
            }
        }

        /// <summary>Solo en el anfitrión, al terminar la partida. La presión no golpea hasta <see cref="Restore"/>.</summary>
        public void StopPressure()
        {
            enabled = false;
            pressure = default;
            nextPressureHit.Value = 0.0;
        }

        /// <summary>Solo en el anfitrión. Como nuevo y sin presión. La energía que devuelven las averías queda libre.</summary>
        public void Restore()
        {
            life.Value = settings.MaxHull;
            for (var i = 0; i < faults.Count; i++)
            {
                SetFault(i, default);
            }

            crashTime = float.NegativeInfinity;
            StopPressure();
            enabled = true;
            UpdateEnergyLimit();
        }

        // Reparar

        /// <summary>Solo en el anfitrión. Avanza el paso pendiente de una avería abierta.</summary>
        /// <param name="share">Parte del paso, de 0 a 1.</param>
        /// <returns>Cierto si lo termina.</returns>
        public bool Advance(int site, float share)
        {
            unshared[site] += share;
            var fault = faults[site];
            var next = fault.Advanced(unshared[site]);
            if (next.IsOpen && next.Step == fault.Step)
            {
                if (unshared[site] >= SharedProgress)
                {
                    SetFault(site, next);
                }

                return false;
            }

            SetFault(site, next);
            if (!next.IsOpen)
            {
                UpdateEnergyLimit();
            }

            return true;
        }

        /// <summary>Solo en el anfitrión. Al dejar de reparar, envía lo que falte.</summary>
        public void ShareProgress()
        {
            for (var i = 0; i < unshared.Length; i++)
            {
                if (unshared[i] > 0f)
                {
                    SetFault(i, faults[i].Advanced(unshared[i]));
                }
            }
        }

        void SetFault(int site, Fault fault)
        {
            unshared[site] = 0f;
            faults[site] = fault;
        }

        // Golpes

        void OnHit(float speed)
        {
            var force = DamageRules.ForceOf(speed, settings);
            if (life.Value <= 0f || force <= 0f || vessel.IsCrossing)
            {
                return;
            }

            if (Time.fixedTime - crashTime >= settings.HitWindow)
            {
                StartCrash();
            }

            // Del mismo choque cuenta el golpe más fuerte: solo se quita la diferencia.
            var loss = DamageRules.LossOf(force, crashShields, settings);
            if (loss <= crashLoss)
            {
                return;
            }

            var before = life.Value;
            life.Value = Mathf.Max(0f, before - (loss - crashLoss));
            crashLoss = loss;
            StruckRpc(before - life.Value);
            if (life.Value <= 0f)
            {
                Destroyed?.Invoke();
                return;
            }

            WorsenCrash(DamageRules.LevelOf(crashLoss, crashRoll, settings));
        }

        void StartCrash()
        {
            crashTime = Time.fixedTime;
            crashShields = vessel.PowerOf(EnergySystem.Shields);
            crashRoll = random.NextDouble();
            crashLoss = 0f;
            crashSite = NoSite;
        }

        // Una por choque: si crece, la agrava en su mismo sitio.
        void WorsenCrash(int level)
        {
            if (level == 0)
            {
                return;
            }

            if (crashSite == NoSite)
            {
                crashSite = FindFreeSite();
            }

            if (crashSite == NoSite || level <= faults[crashSite].Level)
            {
                return;
            }

            OpenFault(crashSite, level);
        }

        void OpenFault(int site, int level)
        {
            SetFault(site, Fault.Create(level));
            UpdateEnergyLimit();
            FaultOpened?.Invoke(level);
        }

        // Al azar entre los libres.
        int FindFreeSite()
        {
            var site = NoSite;
            var free = 0;
            for (var i = 0; i < faults.Count; i++)
            {
                if (!faults[i].IsOpen)
                {
                    free++;
                    if (random.Next(free) == 0)
                    {
                        site = i;
                    }
                }
            }

            return site;
        }

        // Presión. En física, como la profundidad, que mueve Vessel antes que esto.

        void FixedUpdate()
        {
            if (!IsSpawned)
            {
                return;
            }

            WarnLimit();
            if (IsServer)
            {
                Press();
            }
        }

        void WarnLimit()
        {
            if (!isNearLimit && IsNearLimit)
            {
                isNearLimit = true;
                LimitNeared?.Invoke();
            }
            else if (vessel.Depth < vessel.MaxDepth - settings.LimitWarning - settings.LimitWarningReset)
            {
                isNearLimit = false;
            }
        }

        void Press()
        {
            // La cuenta se queda donde iba y sigue al salir.
            if (vessel.IsCrossing)
            {
                nextPressureHit.Value = 0.0;
                return;
            }

            var excess = vessel.Depth - vessel.MaxDepth;
            var isHit = pressure.Step(excess, Time.fixedDeltaTime, settings);
            if (!DamageRules.IsPressed(excess, settings))
            {
                nextPressureHit.Value = 0.0;
                return;
            }

            if (isHit || nextPressureHit.Value == 0.0)
            {
                nextPressureHit.Value = NetworkManager.ServerTime.Time + pressure.SecondsLeft(settings);
            }

            if (isHit)
            {
                StrikeByPressure(excess);
            }
        }

        // Sin escudos. Con las tres averías abiertas, solo quita vida.
        void StrikeByPressure(float excess)
        {
            var before = life.Value;
            life.Value = Mathf.Max(0f, before - DamageRules.PressureLossOf(excess, settings));
            var loss = before - life.Value;
            StruckRpc(loss);
            PressureStruck?.Invoke(loss);
            if (life.Value <= 0f)
            {
                Destroyed?.Invoke();
                return;
            }

            var site = FindFreeSite();
            if (site != NoSite)
            {
                OpenFault(site, DamageRules.PressureLevelOf(excess, random.NextDouble(), settings));
            }
        }

        void UpdateEnergyLimit()
        {
            var limit = vessel.Settings.MaxEnergy;
            for (var i = 0; i < faults.Count; i++)
            {
                if (faults[i].IsOpen)
                {
                    limit -= settings.FaultEnergy[faults[i].Level - 1];
                }
            }

            vessel.SetEnergyLimit(Mathf.Max(settings.MinEnergy, limit));
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        void StruckRpc(float loss) => Struck?.Invoke(loss);
    }
}
