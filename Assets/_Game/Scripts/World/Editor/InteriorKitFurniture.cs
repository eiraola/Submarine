using System.Collections.Generic;
using UnityEngine;
using static Submarine.World.Editor.InteriorKitPlan;

namespace Submarine.World.Editor
{
    /// <summary>
    /// Los muebles de cada tipo de sala, por zonas que nunca tapan una puerta, un hueco, el botín ni el paso:
    /// W, pared; C, esquina; M, centro; B, entre dos celdas, y D, donde se juntan cuatro.
    /// </summary>
    static class InteriorKitFurniture
    {
        public const string MarksMaterial = "InteriorMarks";

        const int UsualTriangles = 6000;
        const int BigTriangles = 12000;

        // Las encimeras del paquete y lo que hay sobre ellas.
        const float Counter = 0.9f;
        const float Hob = 0.93f;
        const float Table = 0.76f;
        const float SteelTable = 0.85f;
        const float Shelf = 0.78f;

        // El centro de lo que va pegado a una pared y no tiene la espalda en su origen.
        const float Corner = -2.42f;

        // Entre dos celdas.
        const float Joint = -3f;

        // Las hojas ocupan 1,6 m: más estrecha, cabe en una esquina.
        static readonly Vector3 PlantScale = new Vector3(0.52f, 0.85f, 0.6f);

        public static void AddTo(List<InteriorKit> kits)
        {
            AddEntrance(kits);
            AddDormitory(kits);
            AddCanteen(kits);
            AddLaboratory(kits);
            AddStore(kits);
            AddControl(kits);
            AddMachines(kits);
            AddCommon(kits);
        }

        static InteriorKit Create(List<InteriorKit> kits, string name, int maxTriangles, Vector3 min, Vector3 max)
        {
            var zone = new Bounds();
            zone.SetMinMax(min, max);
            var kit = new InteriorKit(name, zone, maxTriangles);
            kits.Add(kit);
            return kit;
        }

        static InteriorKit CreateWall(List<InteriorKit> kits, string name) =>
            Create(kits, name, UsualTriangles, new Vector3(-2f, 0f, -Inner), new Vector3(2f, Height, -1.95f));

        static InteriorKit CreateCorner(List<InteriorKit> kits, string name) =>
            Create(kits, name, UsualTriangles, new Vector3(-Inner, 0f, -Inner), new Vector3(-2f, Height, -2f));

        static InteriorKit CreateCenter(List<InteriorKit> kits, string name) =>
            Create(kits, name, UsualTriangles, new Vector3(-1f, 0f, -1f), new Vector3(1f, Height, 1f));

        static InteriorKit CreateBig(List<InteriorKit> kits, string name) =>
            Create(kits, name, BigTriangles, new Vector3(-1.6f, 0f, -4f), new Vector3(1.6f, Height, -2f));

        static void AddEntrance(List<InteriorKit> kits)
        {
            var kit = CreateWall(kits, "Entrance_W0");
            kit.AddOnWall("Libreria", 1.3f, 0f, 1);
            kit.Add("Planta_Alta", 0.2f, 0f, Corner, scale: PlantScale);
            kit.AddOnWall("Tablon_Corcho", -1.1f, 1.7f);
            kit.Add("Banco_Madera", -1.1f, 0f, -2.6f, 0f, 2);

            kit = CreateWall(kits, "Entrance_W1");
            AddLockers(kit, 3, 1.72f, 1);
            kit.AddOnWall("Salvavidas", -0.9f, 1.7f);
            kit.Add("Caja_Militar", -0.9f, 0f, -2.5f, 0f, 2);

            kit = CreateCorner(kits, "Entrance_C0");
            kit.Add("Planta_Alta", Corner, 0f, Corner, 90f, scale: PlantScale);

            // El mostrador es más ancho que la zona y deja 1,6 m a cada lado. En la otra mitad se aparece.
            kit = Create(kits, "Entrance_M0", UsualTriangles, new Vector3(-1.25f, 0f, -0.2f), new Vector3(1.25f, Height, 1f));
            const float desk = 0.79f;
            kit.Add("Mostrador_Recepcion", 0f, 0f, 0.45f, 180f, 1);
            kit.Add("Silla_Oficina", 0.1f, 0f, 0.7f, 180f);
            kit.Add("Monitor_Escritorio", -0.45f, desk, 0.12f, 20f);
            kit.Add("Telefono", 0.55f, desk, 0.12f, 0f);
            kit.Add("Papeles", 0.12f, desk, 0.12f, 0f);

            kit = CreateCenter(kits, "Entrance_M1");
            kit.Add("Banco_Madera", 0f, 0f, 0.1f, 0f, 1);
            kit.Add("Banco_Madera", 0f, 0f, 0.8f, 0f, 2);
            kit.Add("Felpudo", 0f, 0f, -0.6f);
        }

        static void AddDormitory(List<InteriorKit> kits)
        {
            // La litera sale 1 m, y la pared tiene 0,9.
            var kit = CreateWall(kits, "Dormitory_W0");
            kit.AddOnWall("Litera_Madera", 0.93f, 0f, 1, new Vector3(1f, 1f, 0.9f));
            AddLockers(kit, 2, -0.42f, 2);
            kit.AddOnWall("Rejilla_Ventilacion", -1.6f, 2.3f);
            kit.Add("Caja_Lata_Verde", -0.42f, 1.95f, -2.57f, 10f);

            kit = CreateWall(kits, "Dormitory_W1");
            kit.AddOnWall("Libreria", 1.42f, 0f, 1);
            kit.AddOnWall("Libreria", 0.3f, 0f, 1);
            kit.AddOnWall("Tablon_Corcho", 0.86f, 1.8f);
            kit.Add("Silla_Oficina", -0.65f, 0f, -2.42f, 25f);
            kit.Add("Planta_Alta", -1.5f, 0f, Corner, scale: PlantScale);

            kit = CreateWall(kits, "Dormitory_W2");
            AddLockers(kit, 4, 1.72f, 1);
            kit.Add("Banco_Madera", -1.1f, 0f, -2.6f, 0f, 2);
            kit.AddOnWall("Extintor", -0.45f, 1f);
            kit.AddOnWall("Rejilla_Ventilacion", -1.3f, 2.3f);

            kit = CreateCorner(kits, "Dormitory_C0");
            kit.AddOnWall("Taquilla_Amarilla", -2.58f, 0f, 1);
            kit.Add("Caja_Lata_Verde", -2.58f, 1.95f, -2.57f, 10f);

            kit = CreateCorner(kits, "Dormitory_C1");
            kit.Add("Planta_Alta", Corner, 0f, Corner, 90f, scale: PlantScale);

            kit = CreateCenter(kits, "Dormitory_M0");
            kit.Add("Banco_Madera", 0f, 0f, -0.65f, 0f, 1);
            kit.Add("Banco_Madera", 0f, 0f, 0.65f, 0f, 2);
            kit.Add("Caja_Militar", 0f, 0f, 0f, 0f, 3);
            kit.Add("Papeles", 0.1f, 0.44f, 0f);
            kit.Add("Taza_Cafe", -0.3f, 0.44f, 0.1f);

            kit = CreateCenter(kits, "Dormitory_M1");
            kit.Add("Mesa_Microscopio", 0f, 0f, -0.35f, 0f, 1);
            kit.Add("Silla_Oficina", 0.1f, 0f, 0.55f, 180f);
            kit.Add("Papeles", 0.1f, SteelTable, -0.3f);
            kit.Add("Taza_Cafe", -0.4f, SteelTable, -0.2f);
            kit.Add("Caja_Lata_Verde", 0.5f, SteelTable, -0.45f, 15f);

            kit = CreateCenter(kits, "Dormitory_M2");
            kit.Add("Caja_Militar", 0.35f, 0f, 0.2f, 30f, 1);
            kit.Add("Caja_Madera_Pequena", -0.6f, 0f, -0.3f, 0f, 2);
            kit.Add("Taza_Blanca", -0.6f, 0.45f, -0.3f);
            kit.Add("Caja_Lata_Verde", 0.4f, 0.44f, 0.2f, 50f);

            // Espalda con espalda.
            kit = CreateBig(kits, "Dormitory_B0");
            kit.Add("Litera_Madera", 0f, 0f, Joint, 0f, 1);
            kit.Add("Litera_Madera", 0f, 0f, Joint, 180f, 1);

            kit = CreateBig(kits, "Dormitory_B1");
            foreach (var x in new[] { -0.56f, 0.56f })
            {
                kit.Add("Libreria", x, 0f, Joint, 0f, 1);
                kit.Add("Libreria", x, 0f, Joint, 180f, 1);
            }

            kit.Add("Banco_Madera", 0f, 0f, Joint + 0.78f, 0f, 2);
            kit.Add("Banco_Madera", 0f, 0f, Joint - 0.78f, 0f, 3);
            kit.Add("Caja_Lata_Verde", 0.6f, 1.12f, Joint, 20f);
            kit.Add("Cuenco_Fruta", -0.5f, 1.12f, Joint);
        }

        static void AddLockers(InteriorKit kit, int amount, float left, int block)
        {
            for (var i = 0; i < amount; i++)
            {
                kit.AddOnWall("Taquilla_Amarilla", left - 0.51f * i, 0f, block);
            }
        }

        static void AddCanteen(List<InteriorKit> kits)
        {
            var kit = CreateWall(kits, "Canteen_W0");
            kit.AddOnWall("Cocina_Cajonera", 1.5f, 0f, 1);
            kit.AddOnWall("Cocina_Horno", 0.75f, 0f, 1);
            kit.AddOnWall("Cocina_Fregadero", -0.375f, 0f, 1);
            kit.AddOnWall("Cocina_Armario", -1.5f, 0f, 1);

            // Hasta el techo.
            kit.AddOnWall("Campana_Extractora", 0.75f, 1.75f, 2, new Vector3(1f, 1.27f, 1f));
            kit.AddOnWall("Cocina_Alacena", -0.75f, 1.65f, 3);
            kit.Add("Olla_Sopa", 0.92f, Hob, -2.4f, 20f);
            kit.Add("Sarten", 0.55f, Hob, -2.6f, 70f);
            kit.Add("Tabla_Cortar", -1.5f, Counter, -2.5f);

            kit = CreateWall(kits, "Canteen_W1");
            for (var i = 0; i < 3; i++)
            {
                kit.AddOnWall("Cocina_Armario", 1.5f - 0.75f * i, 0f, 1);
            }

            kit.AddOnWall("Cocina_Alacena", 1.125f, 1.6f, 2);
            kit.AddOnWall("Cocina_Alacena", -0.375f, 1.6f, 2);
            foreach (var (x, z) in new[] { (1.6f, -2.6f), (1.45f, -2.5f), (1.3f, -2.62f), (0.6f, -2.6f), (0.45f, -2.5f) })
            {
                kit.Add("Bote_Conserva", x, Counter, z);
            }

            kit.Add("Olla_Tapa", 0f, Counter, -2.5f, 15f);
            kit.Add("Caja_Madera_Pequena", -0.8f, 0f, -2.55f, 0f, 3);
            kit.Add("Caja_Madera_Pequena", -0.8f, 0.45f, -2.55f, 180f, 3);
            kit.Add("Bidon", -1.55f, 0f, -2.5f, 0f, 4);

            kit = CreateWall(kits, "Canteen_W2");
            kit.AddOnWall("Cocina_Fregadero", 1.1f, 0f, 1);
            kit.AddOnWall("Cocina_Cajonera", -0.025f, 0f, 1);
            kit.AddOnWall("Cucharones_Pared", 1.1f, 1.9f);
            kit.AddOnWall("Tablon_Corcho", -1.2f, 1.7f);
            kit.Add("Taburete_Madera", -0.85f, 0f, -2.4f);
            kit.Add("Taburete_Madera", -1.5f, 0f, -2.5f, 40f);
            kit.Add("Cuenco_Fruta", -0.1f, Counter, -2.5f);
            kit.AddOnWall("Extintor", 0.1f, 1.4f);

            kit = CreateCorner(kits, "Canteen_C0");
            kit.Add("Bidon", -2.5f, 0f, -2.5f, 0f, 1);

            kit = CreateCorner(kits, "Canteen_C1");
            kit.Add("Papelera_Pedal", -2.45f, 0f, -2.55f, 0f, 1);
            kit.AddOnWall("Extintor", -2.45f, 1.1f);

            kit = CreateCenter(kits, "Canteen_M0");
            kit.Add("Mesa_Comedor", 0f, 0f, 0f, 0f, 1);
            kit.Add("Banco_Madera", 0f, 0f, -0.75f, 0f, 2);
            kit.Add("Banco_Madera", 0f, 0f, 0.75f, 0f, 3);
            AddMeal(kit, 0f, 0f, 1f);

            kit = CreateCenter(kits, "Canteen_M1");
            kit.Add("Mesa_Acero", 0f, 0f, 0f, 0f, 1);
            foreach (var x in new[] { -0.45f, 0.45f })
            {
                kit.Add("Taburete_Madera", x, 0f, -0.7f);
                kit.Add("Taburete_Madera", x, 0f, 0.7f, 30f);
            }

            kit.Add("Botella_Leche", 0.3f, SteelTable, 0.1f);
            kit.Add("Cuenco_Fruta", -0.1f, SteelTable, 0f);
            kit.Add("Taza_Blanca", 0.5f, SteelTable, -0.2f);

            // Con prisa: la mesa torcida y un banco volcado.
            kit = CreateCenter(kits, "Canteen_M2");
            kit.Add("Mesa_Comedor", 0f, 0f, -0.25f, 20f, 1, scale: new Vector3(0.9f, 1f, 0.9f));
            kit.Add("Banco_Madera", 0.05f, 0.17f, 0.95f, 0f, 2, 90f);
            kit.Add("Plato_Vacio", 0.4f, Table, -0.4f);
            kit.Add("Plato_Vacio", -0.35f, Table, -0.1f);
            kit.Add("Taza_Blanca", 0.05f, Table, -0.2f, 60f);
            kit.Add("Olla_Tapa", 0.75f, 0f, 0.25f, 50f);

            // A 2 m cada una no cabrían dos mesas seguidas.
            kit = CreateBig(kits, "Canteen_B0");
            foreach (var x in new[] { -0.8f, 0.8f })
            {
                kit.Add("Mesa_Comedor", x, 0f, Joint, 0f, 1, scale: new Vector3(0.79f, 1f, 1f));
                kit.Add("Banco_Madera", x, 0f, Joint - 0.75f, 0f, 2, scale: new Vector3(0.9f, 1f, 1f));
                kit.Add("Banco_Madera", x, 0f, Joint + 0.75f, 0f, 3, scale: new Vector3(0.9f, 1f, 1f));
                AddMeal(kit, x, Joint, 0.75f);
            }

            kit = CreateBig(kits, "Canteen_B1");
            kit.Add("Cocina_Armario", 1.125f, 0f, Joint, 0f, 1);
            kit.Add("Cocina_Horno", 0.375f, 0f, Joint, 0f, 1);
            kit.Add("Cocina_Armario", -0.375f, 0f, Joint, 0f, 1);
            kit.Add("Cocina_Cajonera", -1.125f, 0f, Joint, 0f, 1);
            kit.Add("Cocina_Fregadero", -0.75f, 0f, Joint, 180f, 1);
            kit.Add("Cocina_Cajonera", 0.375f, 0f, Joint, 180f, 1);
            kit.Add("Cocina_Armario", 1.125f, 0f, Joint, 180f, 1);
            kit.Add("Campana_Extractora", 0.375f, 1.75f, Joint, 0f, 2, scale: new Vector3(1f, 1.27f, 1f));
            kit.Add("Olla_Sopa", 0.2f, Hob, Joint + 0.4f, 20f);
            kit.Add("Tabla_Cortar", 1.1f, Counter, Joint - 0.3f, 180f);
            kit.Add("Olla_Tapa", -1.1f, Counter, Joint + 0.35f, 40f);
        }

        // Servida para cuatro.
        static void AddMeal(InteriorKit kit, float x, float z, float width)
        {
            kit.Add("Plato_Comida", x + 0.55f * width, Table, z - 0.22f);
            kit.Add("Plato_Comida", x - 0.45f * width, Table, z + 0.22f, 120f);
            kit.Add("Plato_Vacio", x + 0.45f * width, Table, z + 0.24f);
            kit.Add("Plato_Vacio", x - 0.55f * width, Table, z - 0.22f);
            kit.Add("Taza_Cafe", x + 0.2f * width, Table, z + 0.2f, 40f);
            kit.Add("Taza_Blanca", x - 0.2f * width, Table, z - 0.22f, 200f);
            kit.Add("Cuenco_Fruta", x, Table, z);
        }

        static void AddLaboratory(List<InteriorKit> kits)
        {
            var kit = CreateWall(kits, "Laboratory_W0");
            kit.AddOnWall("Mueble_Lab_Puertas", 1.2f, 0f, 1);
            kit.AddOnWall("Mueble_Lab_Cajones", 0.075f, 0f, 1);
            kit.AddOnWall("Lavabo_Pared", -1f, 0f, 2);
            kit.AddOnWall("Vitrina_Lab", 1.2f, 1.5f, 3);
            kit.AddOnWall("Analizador", 0.075f, Counter);
            kit.Add("Matraz_Erlenmeyer", 1.6f, Counter, -2.55f);
            kit.Add("Matraz_Verde", 1.35f, Counter, -2.45f);
            kit.AddOnWall("Rejilla_Ventilacion", -1f, 2.2f);

            kit = CreateWall(kits, "Laboratory_W1");
            const float desk = 0.76f;
            kit.AddOnWall("Escritorio_Lab", 0.8f, 0f, 1);
            kit.Add("Monitor_Lab_A", 1.5f, desk, -2.6f, -15f);
            kit.Add("Monitor_Lab_B", 0.8f, desk, -2.65f);
            kit.Add("Monitor_Lab_C", 0.1f, desk, -2.6f, 15f);
            kit.Add("Teclado", 0.85f, desk, -2.3f);
            kit.AddOnWall("Armario_Lab_Amarillo", 0.8f, 1.6f, 2);
            kit.AddOnWall("Cartel_Peligro", -1.2f, 1.6f);
            kit.Add("Bidon", -1.2f, 0f, -2.52f, 0f, 3);

            kit = CreateWall(kits, "Laboratory_W2");
            kit.Add("Estanteria_Muestras", 1.3f, 0f, -2.58f, 0f, 1);
            kit.Add("Estanteria_Muestras", -0.05f, 0f, -2.58f, 0f, 1);
            kit.Add("Caja_Muestras", 1.5f, Shelf, -2.58f, 5f);
            kit.Add("Cesta_Muestras", 0.95f, Shelf, -2.58f);
            kit.Add("Gradilla_Tubos", 0.2f, Shelf, -2.55f);
            kit.Add("Caja_Muestras", -0.3f, Shelf, -2.58f, -10f);
            kit.AddOnWall("Rejilla_Ventilacion", 0.6f, 2.1f);
            AddSwitch(kit, -1.4f);

            kit = CreateCorner(kits, "Laboratory_C0");
            kit.Add("Papelera_Pedal", -2.45f, 0f, -2.55f, 0f, 1);
            kit.AddOnWall("Cartel_Peligro", -2.45f, 1.6f);

            kit = CreateCorner(kits, "Laboratory_C1");
            kit.Add("Bidon", -2.5f, 0f, -2.5f, 0f, 1);
            kit.Add("Caja_Muestras", -2.5f, 0.86f, -2.5f, 20f);

            kit = CreateCenter(kits, "Laboratory_M0");
            kit.Add("Tanque_Coral", 0f, 0f, 0f, 0f, 1);
            AddRiser(kit, 0f, 2.35f, 0f, Height);

            kit = CreateCenter(kits, "Laboratory_M1");
            kit.Add("Mesa_Acero", 0f, 0f, -0.1f, 0f, 1);
            kit.Add("Taburete_Lab", 0.1f, 0f, 0.68f);
            kit.Add("Bandeja_Muestras", 0.1f, SteelTable, 0f);
            kit.Add("Placa_Petri", -0.25f, SteelTable, 0.1f);
            kit.Add("Placa_Petri", -0.4f, SteelTable, -0.05f);
            kit.Add("Caja_Muestras", 0.6f, SteelTable, -0.2f, 10f);
            kit.Add("Matraz_Redondo", -0.65f, SteelTable, -0.2f);

            // Una isla amarilla.
            kit = CreateCenter(kits, "Laboratory_M2");
            kit.Add("Mueble_Lab_Puertas", 0f, 0f, -0.1f, 0f, 1);
            kit.Add("Mueble_Lab_Puertas", 0f, 0f, -0.1f, 180f, 1);
            kit.Add("Microscopio_Lab", 0.35f, Counter, 0.2f);
            kit.Add("Gradilla_Tubos", -0.3f, Counter, 0.25f, 10f);
            kit.Add("Matraz_Verde", -0.5f, Counter, -0.35f);
            kit.Add("Vaso_Precipitados_Lab", -0.2f, Counter, -0.4f);
            kit.Add("Monitor_Lab_A", 0.3f, Counter, -0.35f, 180f);
            kit.Add("Taburete_Madera", 0.35f, 0f, 0.76f);

            // Los dos tanques, unidos por arriba.
            kit = CreateBig(kits, "Laboratory_B0");
            const float pipe = 2.725f;
            kit.Add("Tanque_Algas", 0.75f, 0f, Joint, 0f, 1);
            kit.Add("Tanque_Coral", -0.75f, 0f, Joint, 0f, 2);
            kit.Add("Ducto_Codo", 0.75f, pipe, Joint, 0f);
            kit.Add("Ducto_Codo", -0.75f, pipe, Joint, 180f);
            kit.Add("Ducto_0_75m", 0.375f, pipe, Joint);

            kit = CreateBig(kits, "Laboratory_B1");
            kit.Add("Escritorio_Lab", 0f, 0f, Joint, 0f, 1);
            kit.Add("Mueble_Lab_Puertas", 0.375f, 0f, Joint, 180f, 2);
            kit.Add("Mueble_Lab_Cajones", -0.75f, 0f, Joint, 180f, 2);
            kit.Add("Monitor_Lab_B", 0.5f, desk, Joint + 0.25f, -10f);
            kit.Add("Monitor_Lab_C", -0.3f, desk, Joint + 0.25f, 10f);
            kit.Add("Teclado", 0.1f, desk, Joint + 0.55f);
            kit.Add("Analizador", -0.75f, Counter, Joint - 0.05f, 180f);
            kit.Add("Microscopio_Lab", 0.2f, Counter, Joint - 0.35f, 180f);
            kit.Add("Matraz_Erlenmeyer", 0.6f, Counter, Joint - 0.3f);
            kit.Add("Matraz_Redondo", 0.85f, Counter, Joint - 0.35f);

            // Medio metido bajo la mesa.
            kit.Add("Taburete_Lab", 0.1f, 0f, Joint + 0.7f);
        }

        /// <summary>Un ducto en vertical.</summary>
        static void AddRiser(InteriorKit kit, float x, float bottom, float z, float top)
        {
            foreach (var (name, size) in new[] { ("Ducto_1_5m", 1.5f), ("Ducto_0_75m", 0.75f) })
            {
                for (; top - bottom > size - 0.01f; bottom += size)
                {
                    kit.Add(name, x, bottom, z, roll: 90f);
                }
            }

            if (top - bottom > 0.01f)
            {
                kit.Add("Ducto_0_75m", x, bottom, z, roll: 90f, scale: new Vector3((top - bottom) / 0.75f, 1f, 1f));
            }
        }

        // Del techo a un interruptor.
        static void AddSwitch(InteriorKit kit, float x)
        {
            const float half = 0.6f;
            kit.Add("Tubo_Pared_1_5m", x, Height - half, -Inner, roll: 90f, scale: new Vector3(half / 0.75f, 1f, 1f));
            kit.AddOnWall("Tubo_Pared_Bajante", x, Height - 2f * half);
        }

        static void AddStore(List<InteriorKit> kits)
        {
            const float crate = 0.7f;
            const float box = 0.45f;
            var kit = CreateWall(kits, "Store_W0");
            kit.Add("Caja_Madera_Grande", 1.55f, 0f, -2.43f, 0f, 1);
            kit.Add("Caja_Madera_Grande", 0.7f, 0f, -2.43f, 90f, 1);
            kit.Add("Caja_Madera_Grande", 1.2f, crate, -2.43f, 0f, 2);
            kit.Add("Caja_Madera_Pequena", -0.05f, 0f, -2.55f, 0f, 3);
            kit.Add("Caja_Militar", -1.15f, 0f, -2.5f, 0f, 4);
            kit.Add("Caja_Madera_Pequena", -1.2f, 0.44f, -2.52f, 15f);

            // Estanterías altas: una sobre otra.
            kit = CreateWall(kits, "Store_W1");
            const float tier = 0.93f;
            foreach (var x in new[] { -0.05f, 1.3f })
            {
                kit.Add("Estanteria_Muestras", x, 0f, -2.58f, 0f, 1);
                kit.Add("Estanteria_Muestras", x, tier, -2.58f, 0f, 1);
            }

            kit.Add("Caja_Lata_Verde", 1.6f, tier + Shelf, -2.58f, 5f);
            kit.Add("Caja_Muestras", 1.05f, tier + Shelf, -2.58f);
            kit.Add("Bote_Conserva", 0.3f, tier + Shelf, -2.55f);
            kit.Add("Bote_Conserva", 0.15f, tier + Shelf, -2.62f);
            kit.Add("Cesta_Muestras", -0.3f, tier + Shelf, -2.58f);
            kit.AddOnWall("Salvavidas", -1.45f, 1.6f);
            kit.Add("Bidon", -1.45f, 0f, -2.5f, 0f, 2);

            kit = CreateWall(kits, "Store_W2");
            kit.Add("Mesa_Acero", 1.1f, 0f, -2.43f, 0f, 1);
            kit.AddOnWall("Panel_Herramientas", 1.1f, 1.7f);
            kit.Add("Caja_Lata_Verde", 1.6f, SteelTable, -2.5f, 15f);
            kit.AddOnWall("Carrete_Manguera", -0.95f, 0f, 2, new Vector3(0.95f, 0.95f, 1f));

            // Su espalda está a 2 cm del origen.
            kit.Add("Helice_Repuesto", -0.9f, 1.4f, -Inner - 0.02f);

            kit = CreateCorner(kits, "Store_C0");
            kit.Add("Bidon", -2.5f, 0f, -2.5f, 0f, 1);

            kit = CreateCorner(kits, "Store_C1");
            kit.Add("Caja_Madera_Pequena", -2.45f, 0f, -2.5f, 0f, 1);
            kit.Add("Caja_Madera_Pequena", -2.45f, box, -2.47f, 20f, 2);

            kit = CreateCenter(kits, "Store_M0");
            kit.Add("Caja_Madera_Grande", 0.42f, 0f, 0.05f, 0f, 1);
            kit.Add("Caja_Madera_Grande", -0.42f, 0f, -0.05f, 90f, 1);
            kit.Add("Caja_Madera_Pequena", 0.05f, crate, 0f, 20f, 2);

            kit = CreateCenter(kits, "Store_M1");
            kit.Add("Bidon", -0.34f, 0f, -0.55f, 0f, 1);
            kit.Add("Bidon", 0.34f, 0f, -0.55f, 40f, 1);
            kit.Add("Bidon", 0f, 0f, 0.03f, 90f, 2);
            kit.Add("Bidon", -0.44f, 0.3f, 0.66f, 0f, 3, roll: 90f);

            kit = CreateCenter(kits, "Store_M2");
            kit.Add("Caja_Militar", 0f, 0f, -0.55f, 0f, 1);
            kit.Add("Caja_Militar", 0f, 0.44f, -0.55f, 15f, 2);
            kit.Add("Carrete_Manguera", 0.25f, 0f, 0.25f, 0f, 3);

            kit = CreateBig(kits, "Store_B0");
            foreach (var z in new[] { Joint - 0.41f, Joint + 0.41f })
            {
                for (var i = -1; i <= 1; i++)
                {
                    kit.Add("Caja_Madera_Grande", 0.82f * i, 0f, z, 90f * i, 1);
                }
            }

            kit.Add("Caja_Madera_Grande", 0.45f, crate, Joint - 0.35f, 90f, 2);
            kit.Add("Caja_Madera_Grande", 0.4f, crate, Joint + 0.48f, 0f, 2);
            kit.Add("Caja_Madera_Pequena", -0.7f, crate, Joint, 15f, 3);

            kit = CreateBig(kits, "Store_B1");
            const float deck = 0.16f;
            const float beam = 2.6f;
            kit.Add("Pasarela_3x1_5", 0f, deck, Joint - 0.75f, 0f, 1);
            kit.Add("Motor_Electrico", 0.85f, deck, Joint - 0.3f, 0f, 2);
            kit.Add("Compresor", -0.75f, deck, Joint - 0.32f, 0f, 3);
            kit.Add("Grua_Viga_3m", 0f, beam, Joint);
            kit.Add("Grua_Carro", 0.2f, beam, Joint);
            kit.Add("Grua_Gancho", 0.2f, beam - 0.43f, Joint);

            // El sumergible mide 2,8 x 4,6 x 2,7 y taparía el botín: va al 72 %, de una plaza.
            kit = Create(kits, "Store_D", BigTriangles, new Vector3(-4f, 0f, -5.6f), new Vector3(-2f, Height, -0.4f));
            const float small = 0.72f;
            const float stand = 0.45f;
            const float height = stand + 0.86f * small - 0.03f;
            kit.Add("Tarima_1_5x1_5", Joint, 0f, Joint - 0.75f, 180f, 1);
            kit.Add("Tarima_1_5x1_5", Joint, 0f, Joint + 0.75f, 0f, 1);
            kit.Add("Sumergible", Joint, height, Joint + 0.08f, 0f, 2, scale: Vector3.one * small);
            kit.Add("Sumergible_Helice", Joint, height + 0.15f * small, Joint + 0.08f - 2.24f * small, 0f, scale: Vector3.one * small);
            foreach (var side in new[] { -1f, 1f })
            {
                kit.Add("Grua_Viga_3m", Joint, beam, Joint + 1.28f * side, 90f, scale: new Vector3(0.853f, 1f, 1f));
            }
        }

        static void AddControl(List<InteriorKit> kits)
        {
            // La fila de consolas de la sala de muestra, con el radar.
            var kit = CreateWall(kits, "Control_W0");
            kit.AddOnWall("Consola_Mando_A", 1.2f, 0f, 1);
            kit.AddOnWall("Consola_Mando_B", -0.3f, 0f, 1);
            kit.AddOnWall("Consola_Mando_C", -1.425f, 0f, 1);
            kit.AddOnWall("Pantalla_Radar", 0.3f, 1.8f);
            kit.AddOnWall("Pantalla_Ondas", 1.2f, 1.55f);
            kit.AddOnWall("Pantalla_Barras", 1.2f, 2.06f);
            kit.AddOnWall("Pantalla_Datos", -0.6f, 1.55f);
            kit.AddOnWall("Pantalla_Mapa", -0.6f, 2.06f);
            kit.AddOnWall("Pantalla_Sonar", -1.25f, 1.55f);

            // Un muro de pantallas, sin repetir ninguna, y una sola consola.
            kit = CreateWall(kits, "Control_W1");
            kit.AddOnWall("Consola_Mando_B", 0f, 0f, 1);
            var screens = new[] { "Barras", "Mapa", "Ondas", "Datos" };
            for (var i = 0; i < screens.Length; i++)
            {
                kit.AddOnWall("Pantalla_" + screens[i], 1.05f - 0.7f * i, 1.7f);
            }

            kit.AddOnWall("Panel_Teclas", 1.7f, 1.5f);
            kit.AddOnWall("Panel_Teclas", -1.7f, 1.5f);
            kit.Add("Planta_Alta", 1.4f, 0f, Corner, scale: PlantScale);
            kit.Add("Planta_Alta", -1.4f, 0f, Corner, 90f, scale: PlantScale);

            // Los cuadros de a bordo.
            kit = CreateWall(kits, "Control_W2");
            for (var i = 0; i < 3; i++)
            {
                kit.AddOnWall("Cuadro_Electrico_Int", 1.6f - 0.6f * i, 1.5f);
            }

            kit.AddOnWall("Cables_Pared", 1f, 2.3f);
            kit.AddOnWall("Manometros_Pared", -0.3f, 1.6f);
            kit.AddOnWall("Consola_Mando_C", -1.3f, 0f, 1);
            kit.AddOnWall("Panel_Teclas", -1.3f, 1.6f);
            kit.Add("Caja_Militar", 1f, 0f, -2.5f, 0f, 2);

            kit = CreateCorner(kits, "Control_C0");
            kit.Add("Planta_Alta", Corner, 0f, Corner, 90f, scale: PlantScale);

            kit = CreateCorner(kits, "Control_C1");
            kit.AddOnWall("Consola_Mando_C", -2.45f, 0f, 1, new Vector3(1f, 1f, 0.95f));

            // Dos consolas espalda con espalda, cada una con su silla.
            kit = CreateCenter(kits, "Control_M0");
            kit.Add("Consola_Mando_C", 0f, 0f, 0f, 0f, 1);
            kit.Add("Consola_Mando_C", 0f, 0f, 0f, 180f, 1);
            kit.Add("Silla_Mando", 0.68f, 0f, 0.5f, 200f);
            kit.Add("Silla_Mando", -0.68f, 0f, -0.5f, 20f);

            kit = CreateCenter(kits, "Control_M1");
            kit.Add("Mesa_Acero", 0f, 0f, -0.2f, 0f, 1);
            kit.Add("Silla_Oficina", 0.1f, 0f, 0.6f, 180f);
            kit.Add("Monitor_Escritorio", 0.45f, SteelTable, -0.3f, -15f);
            kit.Add("Telefono", -0.55f, SteelTable, -0.15f, 10f);
            kit.Add("Papeles", -0.05f, SteelTable, -0.1f);
            kit.Add("Taza_Cafe", -0.3f, SteelTable, -0.35f);

            // El puesto del capitán.
            kit = CreateCenter(kits, "Control_M2");
            const float stage = 0.45f;
            kit.Add("Tarima_1_5x1_5", 0f, 0f, 0f, 180f, 1);
            kit.Add("Silla_Mando", 0f, stage, 0.1f, 180f);
            kit.Add("Barandilla_1_5m", 0f, stage, -0.68f);

            kit = CreateBig(kits, "Control_B0");
            foreach (var yaw in new[] { 0f, 180f })
            {
                kit.Add("Consola_Mando_A", 0.75f, 0f, Joint, yaw, 1);
                kit.Add("Consola_Mando_B", -0.75f, 0f, Joint, yaw, 1);
                kit.Add("Pantalla_Radar", 0f, 1.69f, Joint, yaw);
            }

            kit = CreateBig(kits, "Control_B1");
            foreach (var x in new[] { -0.75f, 0.75f })
            {
                kit.Add("Tarima_1_5x1_5", x, 0f, Joint, 0f, 1);
                kit.Add("Silla_Mando", x, stage, Joint - 0.35f, -20f * x);
            }

            kit.Add("Consola_Mando_C", 0f, stage, Joint + 0.65f, 180f, 2);
            kit.Add("Barandilla_3m", 0f, stage, Joint + 0.7f);
        }

        static void AddMachines(List<InteriorKit> kits)
        {
            var kit = CreateWall(kits, "Machines_W0");
            kit.AddOnWall("Compresor", 1.35f, 0f, 1);
            kit.AddOnWall("Manometros_Pared", 1.35f, 1.9f);
            kit.AddOnWall("Bomba_Pared", 0f, 1.3f, 2);
            kit.AddOnWall("Motor_Electrico", -1.35f, 0f, 3);
            kit.AddOnWall("Cuadro_Electrico_Int", -1.35f, 1.6f);

            // Un arco de ductos que baja a los lados y, en medio, a un compresor.
            kit = CreateWall(kits, "Machines_W1");
            const float pipe = 2.625f;
            const float pipeZ = -2.5f;
            const float elbow = 0.375f;
            kit.Add("Ducto_Codo", 1.5f, pipe, pipeZ, 0f);
            kit.Add("Ducto_0_75m", 1.125f, pipe, pipeZ);
            kit.Add("Ducto_T", 0f, pipe, pipeZ);
            kit.Add("Ducto_0_75m", -elbow, pipe, pipeZ);
            kit.Add("Ducto_Codo", -1.5f, pipe, pipeZ, 180f);
            AddRiser(kit, 1.5f, 0f, pipeZ, pipe - elbow);
            AddRiser(kit, -1.5f, 0f, pipeZ, pipe - elbow);
            AddRiser(kit, 0f, 0.94f, pipeZ, pipe - elbow);
            kit.AddOnWall("Compresor", -0.13f, 0f, 1);
            kit.AddOnWall("Cuadro_Electrico_Int", 0.75f, 1.5f);
            kit.AddOnWall("Manometros_Pared", -0.75f, 1.86f);

            kit = CreateWall(kits, "Machines_W2");
            kit.AddOnWall("Panel_Herramientas", 1f, 1.7f);
            kit.AddOnWall("Carrete_Manguera", 1.2f, 0f, 1);
            kit.Add("Bidon", -1.2f, 0f, -2.5f, 0f, 2);
            kit.Add("Caja_Lata_Verde", -1.2f, 0.86f, -2.5f, 20f);
            kit.AddOnWall("Extintor", -0.5f, 1.2f);
            kit.AddOnWall("Rejilla_Ventilacion", -1.2f, 1.9f);

            kit = CreateCorner(kits, "Machines_C0");
            AddRiser(kit, -2.62f, 0f, -2.24f, Height);
            AddRiser(kit, -2.24f, 0f, -2.62f, Height);

            kit = CreateCorner(kits, "Machines_C1");
            kit.Add("Bidon", -2.5f, 0f, -2.4f, 0f, 1);
            AddSwitch(kit, -2.45f);

            // Dos compresores con el mismo ducto al techo.
            kit = CreateBig(kits, "Machines_B0");
            const float joint = 0.5f;
            kit.Add("Compresor", 0.95f, 0f, Joint - 0.32f, 0f, 1);
            kit.Add("Compresor", -0.95f, 0f, Joint - 0.32f, 0f, 2);
            kit.Add("Ducto_T", 0f, joint, Joint, 0f, 3, roll: 180f);
            AddRiser(kit, 0f, joint + elbow, Joint, Height);

            kit = CreateBig(kits, "Machines_B1");
            const float deck = 0.16f;
            kit.Add("Pasarela_3x1_5", 0f, deck, Joint - 0.75f, 0f, 1);
            foreach (var side in new[] { -1f, 1f })
            {
                kit.Add("Motor_Electrico", 0.7f * side, deck, Joint - 0.3f, 0f, 2);
                kit.Add("Barandilla_3m", 0f, deck, Joint + 0.69f * side);
            }
        }

        static void AddCommon(List<InteriorKit> kits)
        {
            // El paquete no trae maletas.
            var kit = CreateCorner(kits, "Luggage");
            kit.Add("Caja_Militar", -2.42f, 0f, -2.58f, 0f, 1, scale: new Vector3(0.8f, 0.9f, 0.8f));
            kit.Add("Caja_Lata_Verde", -2.55f, 0.4f, -2.6f, 15f);
            kit.Add("Caja_Muestras", -2.2f, 0.4f, -2.6f, -10f, scale: Vector3.one * 0.8f);
            kit.AddOnWall("Salvavidas", -2.42f, 1.3f);

            kit = CreateCenter(kits, "TreasureCenter");
            kit.Add("Litera_Madera", 0f, 0f, -0.98f, 0f, 1, scale: new Vector3(0.94f, 1f, 1f));
            kit.Add("Caja_Militar", 0.4f, 0f, 0.55f, 0f, 2);
            kit.Add("Caja_Militar", 0.4f, 0.44f, 0.55f, 12f, 3);
            kit.Add("Caja_Madera_Pequena", -0.55f, 0f, 0.5f, 0f, 4);
            kit.Add("Papeles", -0.55f, 0.45f, 0.5f);

            kit = Create(kits, "Lamp_Techo", UsualTriangles, new Vector3(-1f, 2.8f, -2.2f), new Vector3(1f, Height, -1.82f));
            kit.Add("Fluorescente_Techo", 0f, Height, -2f);

            kit = Create(kits, "Lamp_Colgante", UsualTriangles, new Vector3(-0.3f, 2.3f, -0.3f), new Vector3(0.3f, Height, 0.3f));
            kit.Add("Lampara_Colgante", 0f, Height, 0f);

            AddMarks(kits, "Marks", 1.4f);
            AddMarks(kits, "MarksDouble", -1.4f, 1.4f);
        }

        // Cinco días: cuatro rayas y la que las tacha.
        static void AddMarks(List<InteriorKit> kits, string name, params float[] centers)
        {
            const float depth = 0.02f;
            const float height = 1.45f;
            const float z = -Inner + depth / 2f;
            var kit = Create(kits, name, UsualTriangles, new Vector3(-2f, 1.1f, -Inner), new Vector3(2f, 1.8f, -Inner + depth));
            foreach (var x in centers)
            {
                for (var i = 0; i < 4; i++)
                {
                    kit.AddBox(MarksMaterial, new Vector3(x + (i - 1.5f) * 0.14f, height, z), new Vector3(0.05f, 0.5f, depth));
                }

                kit.AddBox(MarksMaterial, new Vector3(x, height, z), new Vector3(0.62f, 0.05f, depth), 25f);
            }
        }
    }
}
