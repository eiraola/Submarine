using System;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>
    /// La vida del casco y sus averías. El anfitrión agrupa los golpes en choques, y las averías bajan la energía disponible.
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

        // Solo en el anfitrión. Lo que ha avanzado cada sitio y aún no está en faults.
        readonly float[] unshared = new float[SiteCount];

        /// <summary>Solo en el anfitrión. La vida ha llegado a cero.</summary>
        public event Action Destroyed;

        /// <summary>Solo en el anfitrión. Con su nivel; otra vez si el mismo choque la agrava.</summary>
        public event Action<int> FaultOpened;

        /// <summary>En todos los equipos. Vida perdida.</summary>
        public event Action<float> Struck;

        public DamageSettings Settings => settings;
        public float Life => life.Value;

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

        /// <summary>Solo en el anfitrión. Como nuevo. La energía que devuelven las averías queda libre.</summary>
        public void Restore()
        {
            life.Value = settings.MaxHull;
            for (var i = 0; i < faults.Count; i++)
            {
                SetFault(i, default);
            }

            crashTime = float.NegativeInfinity;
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
            if (life.Value <= 0f || force <= 0f)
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

            OpenFault(DamageRules.LevelOf(crashLoss, crashRoll, settings));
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
        void OpenFault(int level)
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

            SetFault(crashSite, Fault.Create(level));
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
