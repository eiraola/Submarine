using Submarine.Piloting;
using Submarine.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace Submarine.UI
{
    /// <summary>
    /// Rellena RadarScreen.uxml, la pantalla de la cabina, igual para todos. Sin reglas propias: usa <see cref="RadarRules"/>.
    /// </summary>
    public sealed class RadarScreen : MonoBehaviour
    {
        const string HiddenClass = "hidden";
        const string SweepingClass = "sweeping";
        const string ReadyClass = "radar-status--ready";
        const string ChangedClass = "energy--changed";
        const string LabelLeftClass = "radar-contact--label-left";
        const long RefreshMs = 50;

        // Píxeles, fijados en RadarScreen.uss. El mapa mide el doble de su radio.
        const float MapRadius = 300f;
        const float LabelLeftFrom = 150f;
        const float RangeLineWidth = 2f;
        const float EdgeLineWidth = 4f;

        // Líneas de distancia, contando el borde.
        const int RangeLines = 5;

        // Ningún valor real: obliga a escribir el primer texto.
        const int NotShown = int.MinValue;

        // Grados de Painter2D: el 0 es la derecha.
        const float Up = -90f;

        [SerializeField] UIDocument document;
        [SerializeField] Vessel vessel;
        [SerializeField] Radar radar;
        [SerializeField] ReturnBeacon beacon;
        [SerializeField] EnergyPanel energyPanel;

        Label status, energy;
        VisualElement cone, ranges, beaconArrow, beaconHere, contactLayer;

        // Uno por objetivo, en el orden de RadarContact.Id, con el número que tiene escrito.
        VisualElement[] contacts;
        Label[] heights;
        int[] shownHeights;

        int shownUnits = NotShown, shownDemand, shownChange;

        // De 0 a 1. La energía con la que está dibujado el cono: su alcance y su apertura.
        float shownPower;

        // La actualización se va con el documento.
        void Start()
        {
            var root = document.rootVisualElement;
            status = root.Q<Label>("radarStatus");
            energy = root.Q<Label>("radarEnergy");
            cone = root.Q("radarCone");
            SetVisible(cone, false);
            beaconArrow = root.Q("radarBeaconArrow");
            beaconHere = root.Q("radarBeaconHere");
            cone.generateVisualContent += DrawCone;
            ranges = root.Q("radarRanges");
            ranges.generateVisualContent += DrawRanges;
            root.Q<Label>("radarRangeLegend").text = RadarScreenText.RangeLegend(radar.Settings.Range / RangeLines);
            contactLayer = root.Q("radarContacts");
            radar.TargetsChanged += CreateContacts;
            CreateContacts();
            root.schedule.Execute(Refresh).Every(RefreshMs);
        }

        void OnDestroy() => radar.TargetsChanged -= CreateContacts;

        // Con cada mapa.
        void CreateContacts()
        {
            contactLayer.Clear();
            var targets = radar.Targets;
            contacts = new VisualElement[targets.Count];
            heights = new Label[targets.Count];
            shownHeights = new int[targets.Count];
            for (var i = 0; i < targets.Count; i++)
            {
                var contact = new VisualElement { pickingMode = PickingMode.Ignore };
                contact.AddToClassList("radar-contact");
                contact.AddToClassList(SizeClass(RadarRules.SizeOf(targets[i].Width)));
                contact.EnableInClassList("radar-contact--ring", targets[i].Shape == RadarShape.Ring);
                contact.AddToClassList(HiddenClass);

                var height = new Label { pickingMode = PickingMode.Ignore };
                height.AddToClassList("radar-contact-height");
                contact.Add(height);
                contactLayer.Add(contact);

                contacts[i] = contact;
                heights[i] = height;
                shownHeights[i] = NotShown;
            }
        }

        static string SizeClass(RadarSize size)
        {
            switch (size)
            {
                case RadarSize.Small: return "radar-contact--small";
                case RadarSize.Medium: return "radar-contact--medium";
                default: return "radar-contact--large";
            }
        }

        // Hacia arriba. Solo se repite si cambia la energía: para la dirección se gira el elemento.
        void DrawCone(MeshGenerationContext context)
        {
            var center = new Vector2(MapRadius, MapRadius);
            var halfBeam = radar.Settings.BeamAngle * shownPower / 2f;
            var painter = context.painter2D;
            painter.fillColor = cone.resolvedStyle.color;
            painter.BeginPath();
            painter.MoveTo(center);
            painter.Arc(center, MapRadius * shownPower, Up - halfBeam, Up + halfBeam);
            painter.ClosePath();
            painter.Fill();
        }

        // Por dentro del radio, para que el borde no se salga del mapa.
        void DrawRanges(MeshGenerationContext context)
        {
            var center = new Vector2(MapRadius, MapRadius);
            var painter = context.painter2D;
            painter.strokeColor = ranges.resolvedStyle.color;
            for (var i = 1; i <= RangeLines; i++)
            {
                var width = i == RangeLines ? EdgeLineWidth : RangeLineWidth;
                painter.lineWidth = width;
                painter.BeginPath();
                painter.Arc(center, MapRadius * i / RangeLines - width / 2f, 0f, 360f);
                painter.ClosePath();
                painter.Stroke();
            }
        }

        void Refresh()
        {
            if (!radar.IsSpawned)
            {
                return;
            }

            var now = radar.NetworkManager.ServerTime.Time;
            ShowStatus(now);
            ShowEnergy();
            for (var i = 0; i < contacts.Length; i++)
            {
                ShowContact(i, now);
            }

            ShowBeacon();
        }

        void ShowStatus(double now)
        {
            var hasOperator = radar.Seat.OccupantId != Seat.Nobody;
            var current = RadarScreenText.StatusOf(now - radar.Sweep.StartTime, hasOperator, radar.Power > 0f,
                radar.Settings);

            // Son textos fijos: Label no hace nada si no cambia.
            status.text = RadarScreenText.Status(current);
            status.EnableInClassList(ReadyClass, current == RadarStatus.Ready);

            // Mientras barre, el cono señala lo que se barrió, aunque el operador ya esté girando.
            var isSweeping = current == RadarStatus.Sweeping;
            cone.EnableInClassList(SweepingClass, isSweeping);
            cone.style.rotate = RotateTo(isSweeping ? radar.Sweep.Direction : radar.Direction);
            ShowConePower(isSweeping ? radar.Sweep.Power : radar.Power);
        }

        void ShowConePower(float power)
        {
            SetVisible(cone, power > 0f);
            if (power != shownPower)
            {
                shownPower = power;
                cone.MarkDirtyRepaint();
            }
        }

        void ShowEnergy()
        {
            var units = vessel.UnitsOf(EnergySystem.Radar);
            var demand = vessel.DemandOf(EnergySystem.Radar);
            var change = energyPanel.ChangeOf(EnergySystem.Radar);
            if (units != shownUnits || demand != shownDemand || change != shownChange)
            {
                shownUnits = units;
                shownDemand = demand;
                shownChange = change;
                energy.text = EnergyText.Radar(units, demand, radar.Range, change);
                energy.EnableInClassList(ChangedClass, change != 0);
            }
        }

        void ShowContact(int id, double now)
        {
            var isVisible = TryFindContact(id, out var contact) && IsShown(contact, now);
            SetVisible(contacts[id], isVisible);
            if (!isVisible)
            {
                return;
            }

            var position = RadarScreenText.MapPosition(vessel.OffsetTo(contact.Position), MapRadius / radar.Settings.Range);
            contacts[id].style.translate = new Translate(position.x, position.y);
            contacts[id].style.opacity = RadarRules.Opacity(now - contact.DetectedAt, radar.Settings);
            contacts[id].EnableInClassList(LabelLeftClass, position.x > LabelLeftFrom);

            var height = RadarRules.HeightValue(vessel.Depth, -contact.Position.y, radar.Settings);
            if (height != shownHeights[id])
            {
                shownHeights[id] = height;
                heights[id].text = RadarScreenText.Height(height);
            }
        }

        bool TryFindContact(int id, out RadarContact contact)
        {
            for (var i = 0; i < radar.ContactCount; i++)
            {
                contact = radar.GetContact(i);
                if (contact.Id == id)
                {
                    return true;
                }
            }

            contact = default;
            return false;
        }

        // Se mira cada vez: si vuelve a entrar antes de caducar, reaparece.
        bool IsShown(RadarContact contact, double now)
        {
            var depth = -contact.Position.y;
            return RadarRules.Opacity(now - contact.DetectedAt, radar.Settings) > 0f
                && RadarRules.IsInRange(vessel.OffsetTo(contact.Position), vessel.Depth, depth, radar.Settings)
                && RadarRules.IsSameLayer(contact.Shape, vessel.Depth, depth, vessel.Settings.SecondLayerDepth);
        }

        void ShowBeacon()
        {
            var isInRange = beacon.IsDropped
                && RadarRules.IsBeaconInRange(vessel.Depth, -beacon.Position.y, radar.Settings);
            var offset = vessel.OffsetTo(beacon.Position);
            var isHere = offset.magnitude < radar.Settings.CenterRadius;
            SetVisible(beaconHere, isInRange && isHere);
            SetVisible(beaconArrow, isInRange && !isHere);
            beaconArrow.style.rotate = RotateTo(RadarRules.Bearing(offset));
        }

        static Rotate RotateTo(float degrees) => new Rotate(Angle.Degrees(degrees));

        static void SetVisible(VisualElement element, bool isVisible)
        {
            element.EnableInClassList(HiddenClass, !isVisible);
        }
    }
}
