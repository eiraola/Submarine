using System.Collections.Generic;

namespace Submarine.Piloting.Editor
{
    /// <summary>
    /// Dónde va cada pieza del interior. En metros, en el espacio del casco: X a estribor, H sobre el suelo y Z a proa.
    /// Giro, en grados, hacia donde mira el frente: 0 proa, 90 estribor, 180 popa y 270 babor.
    /// </summary>
    static class SubmarineInteriorPlan
    {
        public readonly struct Piece
        {
            public readonly string Name;
            public readonly float X, H, Z, Yaw, Pitch, Scale;

            /// <summary>Lleva una caja de colisión con sus límites.</summary>
            public readonly bool IsSolid;

            public Piece(string name, float x, float h, float z, float yaw, bool solid = false, float pitch = 0f, float scale = 1f)
            {
                Name = name;
                X = x;
                H = h;
                Z = z;
                Yaw = yaw;
                Pitch = pitch;
                Scale = scale;
                IsSolid = solid;
            }
        }

        /// <summary>Una caja de colisión que no sale de una pieza. X, H y Z son su centro.</summary>
        public readonly struct Block
        {
            public readonly string Name;
            public readonly float X, H, Z, Width, Height, Length, Yaw;

            public Block(string name, float x, float h, float z, float width, float height, float length, float yaw = 0f)
            {
                Name = name;
                X = x;
                H = h;
                Z = z;
                Width = width;
                Height = height;
                Length = length;
                Yaw = yaw;
            }
        }

        /// <summary>Un mamparo con puerta: el acabado de cada cara y el nombre de la sala a la que lleva.</summary>
        public readonly struct Door
        {
            public readonly float Z;
            public readonly string BowFinish, SternFinish, ToStern, ToBow;

            public Door(float z, string bowFinish, string sternFinish, string toStern, string toBow)
            {
                Z = z;
                BowFinish = bowFinish;
                SternFinish = sternFinish;
                ToStern = toStern;
                ToBow = toBow;
            }
        }

        // Módulos de 2 m: su centro y su acabado.
        static (float Z, string Finish)[] Modules => new[]
        {
            (2f, "Metal"), (0f, "Metal"),
            (-2f, "Metal"), (-4f, "Metal"), (-6f, "Metal"),
            (-8f, "Metal"), (-10f, "Metal"),
            (-12f, "Madera"), (-14f, "Madera"),
            (-16f, "Verde"), (-18f, "Verde"), (-20f, "Verde"),
            (-22f, "Madera")
        };

        // Los que cambian una pieza por otra con hueco.
        const float HatchModule = -2f;
        const float AirlockModule = -4f;

        static readonly float[] Frames = { 3f, 1f, -3f, -5f, -9f, -13f, -17f, -19f, -23f };

        public static Door[] Doors => new[]
        {
            new Door(-1f, "", "", "Carga", "Cabina"),
            new Door(-7f, "", "", "Enfermería", "Carga"),
            new Door(-11f, "", "_Madera", "Cocina", "Enfermería"),
            new Door(-15f, "_Madera", "_Verde", "Máquinas", "Cocina"),
            new Door(-21f, "_Verde", "_Madera", "Camarotes", "Máquinas")
        };

        /// <summary>Todas: el casco y lo de dentro.</summary>
        public static List<Piece> CreatePieces()
        {
            var pieces = new List<Piece>(Furniture)
            {
                new Piece("Casco_Proa", 0f, 0f, 3f, 90f),
                new Piece("Suelo_Proa", 0f, 0f, 3f, 90f),
                new Piece("Cupula_Observacion", 0f, 0f, 5f, 90f),
                new Piece("Casco_Popa", 0f, 0f, -23f, 270f),
                new Piece("Suelo_Popa", 0f, 0f, -23f, 270f),
                new Piece("Mamparo_Popa", 0f, 0f, -25f, 90f)
            };
            foreach (var (z, finish) in Modules)
            {
                pieces.Add(new Piece("Pared_" + finish, 0f, 0f, z, 90f));
                pieces.Add(new Piece("Pared_" + finish, 0f, 0f, z, 270f));
                pieces.Add(new Piece(z == HatchModule ? "Techo_Escotilla" : "Techo_" + finish, 0f, 0f, z, 90f));
                pieces.Add(new Piece("Suelo_Placa_2x2", -1f, 0f, z, 90f));
                pieces.Add(new Piece(z == AirlockModule ? "Suelo_Esclusa_2x2" : "Suelo_Placa_2x2", 1f, 0f, z, 90f));
                pieces.Add(new Piece("Tubo_Grueso_Cobre_2m", -1.1f, PipeHeight, z - 1f, 90f));
                pieces.Add(new Piece("Tubo_Fino_Cobre_1m", 1.1f, PipeHeight, z - 1f, 90f));
                pieces.Add(new Piece("Tubo_Fino_Cobre_1m", 1.1f, PipeHeight, z, 90f));
                pieces.Add(new Piece("Soporte_Tubo_Techo", -1.1f, HangerHeight, z + 0.5f, 90f));
                pieces.Add(new Piece("Soporte_Tubo_Techo", 1.1f, HangerHeight, z + 0.5f, 90f));
            }

            foreach (var z in Frames)
            {
                pieces.Add(new Piece("Cuaderna", 0f, 0f, z, 90f));
            }

            foreach (var door in Doors)
            {
                // Cada pieza solo tiene su acabado por delante: van dos, espalda con espalda.
                pieces.Add(new Piece("Mamparo_Puerta" + door.BowFinish, 0f, 0f, door.Z + FaceOffset, 90f));
                pieces.Add(new Piece("Mamparo_Puerta" + door.SternFinish, 0f, 0f, door.Z - FaceOffset, 270f));

                // Abierta y plegada sobre el mamparo, a estribor.
                pieces.Add(new Piece("Puerta_Estanca", 0.52f, 0f, door.Z + 0.3f, 270f, solid: true));
            }

            return pieces;
        }

        const float FaceOffset = 0.03f;
        const float PipeHeight = 3.05f;
        const float HangerHeight = 3.5f;

        // Los traseros de las mesas entran unos centímetros en la curva de la pared, que los tapa.
        static Piece[] Furniture => new[]
        {
            // Cabina. El timón se hunde para que la rueda no tape la vista.
            new Piece("Silla_Capitan", 0f, 0f, 3.6f, 0f, solid: true),
            new Piece("Timon_Pedestal", 0f, -0.3f, 4.52f, 180f, solid: true),
            new Piece("Timon_Rueda", 0f, 0.68f, 4.35f, 180f),

            // El radar, en la pared de estribor. El marco de su pantalla cuelga de RadarScreen, en la escena.
            // La consola se hunde para no tapar los mandos de ese marco.
            new Piece("Taburete_Plegable", 0.8f, 0f, 2.15f, 90f, solid: true),
            new Piece("Consola_Sonar", 1.97f, -0.17f, 2.15f, 270f, solid: true),
            new Piece("Palancas_Suelo", -1.05f, 0f, 3.75f, 180f),
            new Piece("Mesa_Cartas", -1.97f, 0f, 1.9f, 90f, solid: true),
            new Piece("Mapa_Carta", -2.22f, 1.65f, 1.9f, 90f),
            new Piece("Consola_Indicadores", -1.97f, 0f, 0.3f, 90f, solid: true),
            new Piece("Pantalla_Sonar_Redonda", -2.33f, 1.6f, 0.3f, 90f),
            new Piece("Luz_Pared", -2.3f, 1.95f, 1.1f, 90f),
            new Piece("Pantalla_Datos_01", 2.33f, 1.5f, 1.43f, 270f),
            new Piece("Pantalla_Datos_02", 2.33f, 1.5f, 0.58f, 270f),
            new Piece("Pantalla_Datos_03", 2.33f, 1.5f, 0f, 270f),
            new Piece("Interfono", 2.36f, 1.4f, -0.45f, 270f),
            new Piece("Caja_Madera", 1.72f, 0f, -0.2f, 270f, solid: true),
            new Piece("Lampara_Jaula", 0f, 3.62f, 0.2f, 0f),
            new Piece("Lampara_Jaula", 0f, 3.62f, 2.6f, 0f),

            // Carga y esclusa.
            new Piece("Escalera_Esclusa", 1.6f, 0f, -4f, 270f),
            new Piece("Tapa_Esclusa", 1.98f, 0.68f, -4f, 270f, pitch: -102f),
            new Piece("Traje_Colgado_Ocre", -2f, 0.35f, -3.4f, 90f),
            new Piece("Traje_Colgado_Gris", -2f, 0.35f, -4.1f, 90f),
            new Piece("Estante_Cascos", -2.18f, 2.15f, -3.75f, 90f),
            new Piece("Casco_Buzo", -1.88f, 2.17f, -3.45f, 90f),
            new Piece("Casco_Buzo", -1.88f, 2.17f, -4.05f, 90f),
            new Piece("Armero_Arpones", -1.97f, 0f, -5.4f, 90f, solid: true),
            new Piece("Arpon_01", -1.8f, 0.1f, -4.98f, 90f),
            new Piece("Arpon_02", -1.8f, 0.1f, -5.26f, 90f),
            new Piece("Arpon_03", -1.8f, 0.1f, -5.54f, 90f),
            new Piece("Arpon_01", -1.8f, 0.1f, -5.82f, 90f),
            new Piece("Botellas_Aire", 1.75f, 0f, -6.55f, 270f, solid: true),
            new Piece("Cuerda_Enrollada", -1.35f, 0f, -6.5f, 90f),
            new Piece("Cuerda_Colgada", 2.33f, 1.9f, -5f, 270f),
            new Piece("Cables_Colgantes", 0f, 3.6f, -4f, 90f),
            new Piece("Lampara_Jaula", 0f, 3.62f, -2.6f, 0f),
            new Piece("Lampara_Jaula", 0f, 3.62f, -5.6f, 0f),

            // Enfermería. Entre el escritorio y el mamparo de proa va la camilla: la pone SubmarineEquipmentBuilder.
            new Piece("Escritorio", 1.87f, 0f, -9.98f, 270f, solid: true),
            new Piece("Libro_Abierto", 1.75f, 0.78f, -10.05f, 270f),
            new Piece("Microscopio_Laton", 1.9f, 0.78f, -9.5f, 270f),
            new Piece("Mesa_Laboratorio", -1.75f, 0f, -8.78f, 90f, solid: true),
            new Piece("Microscopio", -1.75f, 0.72f, -8.38f, 90f),
            new Piece("Matraz", -1.65f, 0.72f, -8.73f, 90f),
            new Piece("Tubos_Ensayo", -1.8f, 0.72f, -9.03f, 90f),
            new Piece("Probeta", -1.65f, 0.72f, -9.28f, 90f),
            new Piece("Tanque_Muestras", -1.28f, 0f, -10.2f, 90f, solid: true),
            new Piece("Medusa", -1.28f, 1.55f, -10.2f, 90f),
            new Piece("Tanque_Muestras_Pequeno", -1.5f, 0f, -7.6f, 90f, solid: true),
            new Piece("Especimen_Abisal", -1.5f, 0.95f, -7.6f, 90f),
            new Piece("Notas_Pared", -2.36f, 1.6f, -8.5f, 90f),
            new Piece("Mapa_Mundi", 2.22f, 1.65f, -9.9f, 270f),
            new Piece("Frasco_Especimen_Colgante", -1.6f, 2.9f, -8.8f, 90f),
            new Piece("Lampara_Jaula", 0f, 3.62f, -9.2f, 0f),

            // Cocina.
            new Piece("Mesa_Plegable", 1.35f, 0f, -13.4f, 270f, solid: true),
            new Piece("Taza", 1.25f, 0.72f, -13.15f, 200f),
            new Piece("Taza", 1.4f, 0.72f, -13.65f, 60f),
            new Piece("Taburete_Plegable", 1.35f, 0f, -12.65f, 0f, solid: true),
            new Piece("Taburete_Plegable", 1.35f, 0f, -14.15f, 180f, solid: true),
            new Piece("Estanteria", 1.98f, 0f, -11.75f, 270f, solid: true),
            new Piece("Lata_Viveres", 1.8f, 0.62f, -11.45f, 270f),
            new Piece("Lata_Viveres", 1.8f, 0.62f, -11.6f, 250f),
            new Piece("Lata_Viveres", 1.82f, 0.62f, -11.9f, 280f),
            new Piece("Lata_Viveres", 1.8f, 1.1f, -11.5f, 270f),
            new Piece("Lata_Viveres", 1.8f, 1.1f, -11.8f, 260f),
            new Piece("Lata_Viveres", 1.82f, 1.1f, -11.95f, 280f),
            new Piece("Caja_Viveres", 1.7f, 0f, -14.65f, 270f, solid: true),
            new Piece("Caja_Madera", -1.6f, 0f, -14.55f, 90f, solid: true),
            new Piece("Caja_Viveres", -1.6f, 0.6f, -14.55f, 100f),
            new Piece("Luz_Pared", 2.3f, 1.95f, -13.4f, 270f),
            new Piece("Lampara_Jaula", 0f, 3.62f, -13f, 0f),

            // Máquinas.
            new Piece("Caldera", -1.3f, 0f, -16.1f, 90f, solid: true),
            new Piece("Valvula_Mural", 2.36f, 1.2f, -15.6f, 270f),
            new Piece("Manometro_Tubo", 2.3f, 1.8f, -16.5f, 270f),
            new Piece("Turbina", 1.45f, 0f, -19.45f, 270f, solid: true),
            new Piece("Nucleo_Abisal", 1.45f, 1.17f, -19.35f, 270f),
            new Piece("Caja_Herramientas", -1.7f, 0f, -19f, 90f, solid: true),
            new Piece("Manometro_Mural", -2.2f, 2.25f, -18.6f, 90f),
            new Piece("Manometro_Mural", -2.2f, 2.25f, -19.4f, 90f),
            new Piece("Engranaje_Grande", -1.5f, 1.5f, -20.85f, 90f),
            new Piece("Engranaje_Pequeno", -1.08f, 1.93f, -20.85f, 90f),
            new Piece("Cables_Colgantes", 0f, 3.6f, -18f, 90f),
            new Piece("Lampara_Jaula", 0f, 3.62f, -16.6f, 0f),
            new Piece("Lampara_Jaula", 0f, 3.62f, -20.2f, 0f),

            // Camarotes.
            new Piece("Litera", -1.95f, 0f, -22.15f, 90f, solid: true),
            new Piece("Taquilla", 1.95f, 0f, -21.6f, 270f, solid: true),
            new Piece("Estanteria", 1.95f, 0f, -22.6f, 270f, solid: true),
            new Piece("Libros_Fila_01", 1.78f, 0.62f, -22.45f, 270f),
            new Piece("Libros_Fila_02", 1.78f, 1.1f, -22.65f, 270f),
            new Piece("Hamaca", 0.9f, 1.75f, -23.7f, 90f),
            new Piece("Caja_Madera_Baja", -1.1f, 0f, -23.65f, 90f, solid: true),
            new Piece("Taza", -1.1f, 0.4f, -23.6f, 90f),
            new Piece("Bolsa_Mapas", -1.45f, 1.2f, -24.88f, 0f),
            new Piece("Mapa_Mundi", 0f, 1.75f, -24.9f, 0f),
            new Piece("Lampara_Jaula", 0f, 3.62f, -22f, 0f)
        };

        // Laterales verticales: la curva queda detrás y nadie se mete en ella. En los conos siguen su estrechamiento.
        public static Block[] Blocks => new[]
        {
            // Entero también bajo la esclusa: nadie cae por el pozo.
            new Block("Floor", 0f, -0.1f, -10f, 4.8f, 0.2f, 30.4f),
            new Block("PortSide", -2.1f, 1.8f, -10f, 0.2f, 3.6f, 26f),
            new Block("StarboardSide", 2.1f, 1.8f, -10f, 0.2f, 3.6f, 26f),
            new Block("PortBow", -1.76f, 1.8f, 4f, 0.2f, 3.6f, 2.3f, 19f),
            new Block("StarboardBow", 1.76f, 1.8f, 4f, 0.2f, 3.6f, 2.3f, -19f),
            new Block("PortStern", -1.76f, 1.8f, -24f, 0.2f, 3.6f, 2.3f, -19f),
            new Block("StarboardStern", 1.76f, 1.8f, -24f, 0.2f, 3.6f, 2.3f, 19f),
            new Block("Bow", 0f, 1.8f, 5.05f, 3f, 3.6f, 0.2f),
            new Block("Stern", 0f, 1.8f, -25.05f, 3f, 3.6f, 0.2f)
        };
    }
}
