using System.Collections.Generic;
using Submarine.Piloting;
using Submarine.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace Submarine.UI
{
    /// <summary>
    /// Rellena EnergyScreen.uxml, el panel del casco y de la energía de la cabina, igual para todos salvo la fila que mira cada uno.
    /// </summary>
    public sealed class EnergyScreen : MonoBehaviour
    {
        const string HiddenClass = "hidden";
        const string AimedClass = "energy-row--aimed";
        const string ChangedClass = "energy--changed";
        const string SegmentOnClass = "energy-segment--on";
        const long RefreshMs = 50;

        // Segundos que se resalta un cambio de la energía disponible.
        const float ChangeTime = 2f;

        // El de RadarPanelSettings, que no lo expone.
        const float PixelsPerMeter = 1000f;

        // Ningún valor real: obliga a escribir el primer texto.
        const int NotShown = int.MinValue;

        [SerializeField] UIDocument document;
        [SerializeField] Vessel vessel;
        [SerializeField] EnergyPanel panel;
        [SerializeField] Hull hull;
        [SerializeField] HullEffects hullEffects;

        VisualElement screen, container, hullBar;
        Label free, faults, shieldsNote;
        HullReadout hullReadout;

        // Lo que quita cada avería abierta. Se reutiliza.
        readonly List<int> losses = new List<int>();

        // Lo que hay escrito, para no crear otro texto si no cambia. De las averías, el nivel de cada sitio.
        (int free, int available, int change) shownEnergy;
        int shownFaults = NotShown;

        // 1 o -1, y hasta cuándo se enseña.
        int availableChange;
        float availableChangeEnd;

        // Una por sistema. Vacío hasta que hay datos.
        Row[] rows;
        Rect[] areas;

        // Lo que está dibujado en una fila.
        sealed class Row
        {
            public VisualElement Root, Bar;
            public Label Value;
            public int Units = NotShown, Demand, Change;
        }

        // La actualización se va con el documento.
        void Start()
        {
            var root = document.rootVisualElement;
            screen = root.Q("energyRoot");
            free = root.Q<Label>("energyFree");
            faults = root.Q<Label>("energyFaults");
            hullBar = root.Q("hullBar");
            hullReadout = new HullReadout(root.Q<Label>("hullText"), root.Q("hullFill"), root.Q<Label>("hullLost"));
            container = root.Q("energyRows");
            container.RegisterCallback<GeometryChangedEvent>(_ => MeasureRows());
            root.schedule.Execute(Refresh).Every(RefreshMs);
        }

        void Refresh()
        {
            if (!vessel.IsSpawned)
            {
                return;
            }

            if (rows == null)
            {
                CreateRows();
                hullBar.RemoveFromClassList(HiddenClass);

                // Lo primero que llega no es un cambio.
                shownEnergy = (NotShown, vessel.EnergyLimit, 0);
            }

            if (hullReadout.Refresh(hull))
            {
                hullEffects.PlayCriticalAlarm();
            }

            ShowFree();
            ShowFaults();
            for (var i = 0; i < rows.Length; i++)
            {
                ShowRow(rows[i], (EnergySystem)i);
            }
        }

        void CreateRows()
        {
            var systems = vessel.Settings.EnergySystems;
            rows = new Row[systems.Count];
            areas = new Rect[systems.Count];
            for (var i = 0; i < rows.Length; i++)
            {
                rows[i] = CreateRow(systems[i].Name);
                if ((EnergySystem)i == EnergySystem.Shields)
                {
                    shieldsNote = AddLabel(rows[i].Root, "energy-note", string.Empty);
                }
            }
        }

        Row CreateRow(string systemName)
        {
            var row = new Row { Root = AddElement(container, "energy-row") };
            var line = AddElement(row.Root, "energy-line");
            line.Add(new Label(systemName) { pickingMode = PickingMode.Ignore });
            row.Value = AddLabel(line, "energy-value", string.Empty);
            row.Bar = AddElement(row.Root, "energy-bar");
            return row;
        }

        static VisualElement AddElement(VisualElement parent, string className)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            element.AddToClassList(className);
            parent.Add(element);
            return element;
        }

        static Label AddLabel(VisualElement parent, string className, string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            parent.Add(label);
            return label;
        }

        // La zona que responde es la que se ve. De píxeles, con Y hacia abajo, a metros desde el centro, con Y hacia arriba.
        void MeasureRows()
        {
            if (rows == null)
            {
                return;
            }

            var center = screen.layout.size / 2f;
            for (var i = 0; i < rows.Length; i++)
            {
                var area = container.ChangeCoordinatesTo(screen, rows[i].Root.layout);
                areas[i] = new Rect((area.x - center.x) / PixelsPerMeter, (center.y - area.yMax) / PixelsPerMeter,
                    area.width / PixelsPerMeter, area.height / PixelsPerMeter);
            }

            panel.SetRows(areas);
        }

        void ShowFree()
        {
            var available = vessel.EnergyLimit;
            if (available != shownEnergy.available)
            {
                availableChange = available > shownEnergy.available ? 1 : -1;
                availableChangeEnd = Time.unscaledTime + ChangeTime;
            }

            var change = Time.unscaledTime < availableChangeEnd ? availableChange : 0;
            var energy = (vessel.FreeEnergy, available, change);
            if (energy != shownEnergy)
            {
                shownEnergy = energy;
                free.text = EnergyText.Free(vessel.FreeEnergy, available, change);
                free.EnableInClassList(ChangedClass, change != 0);
            }
        }

        void ShowFaults()
        {
            // Una cifra por sitio.
            var levels = 0;
            for (var i = 0; i < hull.FaultCount; i++)
            {
                levels = levels * 10 + hull.FaultAt(i).Level;
            }

            if (levels == shownFaults)
            {
                return;
            }

            shownFaults = levels;
            losses.Clear();
            for (var i = 0; i < hull.FaultCount; i++)
            {
                var fault = hull.FaultAt(i);
                if (fault.IsOpen)
                {
                    losses.Add(hull.Settings.FaultEnergy[fault.Level - 1]);
                }
            }

            faults.text = RepairText.Faults(losses, vessel.Settings.MaxEnergy, hull.Settings.MinEnergy);
        }

        void ShowRow(Row row, EnergySystem system)
        {
            row.Root.EnableInClassList(AimedClass, panel.Aimed == system);

            var units = vessel.UnitsOf(system);
            var demand = vessel.DemandOf(system);
            var change = panel.ChangeOf(system);
            if (units == row.Units && demand == row.Demand && change == row.Change)
            {
                return;
            }

            if (demand != row.Demand)
            {
                CreateSegments(row.Bar, demand);
            }

            row.Units = units;
            row.Demand = demand;
            row.Change = change;
            row.Value.text = EnergyText.Value(units, demand, change);
            row.Value.EnableInClassList(ChangedClass, change != 0);
            for (var i = 0; i < demand; i++)
            {
                row.Bar[i].EnableInClassList(SegmentOnClass, i < units);
            }

            if (system == EnergySystem.Shields)
            {
                shieldsNote.text = EnergyText.Shields(units, demand, hull.Settings.ShieldReduction);
            }
        }

        // Solo al empezar y al comprar velocidad.
        static void CreateSegments(VisualElement bar, int count)
        {
            bar.Clear();
            for (var i = 0; i < count; i++)
            {
                AddElement(bar, "energy-segment");
            }
        }
    }
}
