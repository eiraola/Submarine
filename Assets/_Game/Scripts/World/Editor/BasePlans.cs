namespace Submarine.World.Editor
{
    /// <summary>
    /// Los seis exteriores. Los grandes y medianos salen de las variantes A a D del paquete, sin agua y con la entrada al frente;
    /// los pequeños son composiciones propias.
    /// </summary>
    static class BasePlans
    {
        const string Smooth = "Ind_Pared_Lisa", Gray = "Ind_Pared_Gris", Pillar = "Ind_Pilar_Esquina", WhiteCorner = "Ind_Esquina_Blanca";
        const string Truss = "Ind_Cercha_X", Posts = "Ind_Postes";
        const string Dome = "Hab_Cubierta_Cupula", FlatRoof = "Hab_Cubierta_Plana";

        /// <summary>Variante A: fábrica con torre, grúa y hangar.</summary>
        public static BaseKit CreateLargeA()
        {
            var kit = new BaseKit(0f, 0f);
            kit.AddBlock(-4.5f, 0f, 1f, 3, 3, Smooth, Pillar, true, null, Posts, Truss);
            kit.Add("Chimenea_Grande", -2.6f, 3f, 10f);
            kit.Add("Chimenea_Grande", -2.6f, 6.2f, 10f);
            kit.Add("Chimenea_Fina", 1.6f, 7.6f, 10f);
            kit.Add("Chimenea_Fina", 2.9f, 7f, 10f);
            kit.Add("Unidad_Clima", 1f, 2.6f, 10f);
            kit.Add("Unidad_Clima", 1.2f, 4.6f, 10f);
            kit.Add("Placa_Techo", -0.6f, 1.4f, 10f);

            // El módulo de la entrada, unido por arriba.
            kit.Replace(Smooth, "Ind_Pared_Conector", 4.5f, 4.5f, 4f, 90f);
            kit.Add("Corredor_Collar", 4.5f, 4.5f, 4f);
            kit.AddCorridor("Corredor_Recto_Ojos", 6f, 4.5f, 4f, 0f);
            kit.AddHab(10.5f, 4.5f, 2, Dome);
            kit.SetFace("Conector", 10.5f, 4.5f, 1, 270f);
            kit.SetFace("Ventana", 10.5f, 4.5f, 1, 0f);
            kit.AddEntrance(10.5f, 4.5f, true);
            kit.AddStairs(10.5f, -1.5f);

            // Balcón con tuberías, encima de la entrada del hangar.
            kit.Replace(Smooth, "Ind_Pared_Rejilla", 4.5f, 1.5f, 4f, 90f);
            kit.Add("Plataforma_3x1_5", 5.25f, 1.5f, 4f, 90f);
            kit.Add("Mensula", 4.5f, 0.5f, 4f, 90f);
            kit.Add("Mensula", 4.5f, 2.5f, 4f, 90f);
            kit.Add("Barandilla_3m", 6f, 1.5f, 4f, 90f);
            kit.Add("Barandilla_1_5m", 5.25f, 0f, 4f);
            kit.AddWallPipe(4.5f, 0.9f, 0f, 4f, 2.25f);
            kit.AddWallPipe(4.5f, 2.1f, 0f, 4f, 2.25f);

            kit.AddHangar(0f, 0f, 0f, "Hangar_Tramo_Ventanas", "Hangar_Tramo_Trampilla");
            kit.AddDock(0f, 0f, 0f, 5, false);
            kit.AddBollards(0f, 0f, 0f, 9.5f, 12.5f);
            kit.Add("Jaula_Carga", -1.35f, -1.4f, 5.5f);
            kit.Add("Jaula_Carga", 1.35f, -1.4f, 5.5f);
            kit.AddWallPipe(4.5f, -0.9f, 0f, 0f, 2.25f);
            kit.AddWallPipe(4.5f, -2.4f, 0f, 0f, 2.25f);
            kit.Add("Contenedor", -1.4f, -1.4f, 0f, 8f);
            kit.Add("Jaula_Carga", 1.7f, -1.6f, 0f, 350f);

            // Detrás: la torre y un corredor con mirador.
            kit.AddTower(2f, 13.5f);
            AddTowerDuct(kit, 2f);
            kit.Replace(Smooth, "Ind_Pared_Conector", -3f, 9f, 1f, 180f);
            kit.Add("Corredor_Collar", -3f, 9f, 1f, 90f);
            kit.AddCorridor("Corredor_Recto_Claraboya", -3f, 10.5f, 1f, 90f);
            kit.AddCorridorEnd("Corredor_Mirador", -3f, 12f, 1f, 90f, 1.3f);
            kit.Add("Corredor_Pata", -3f, 10f, 0f, 90f);
            kit.Add("Corredor_Pata", -3f, 11.6f, 0f, 90f);

            kit.AddCrane(-7.5f, -1.5f, 0f, "Grua_Mastil_Tubo", 1, 205f);
            kit.Add("Tanque_Horizontal", -7.8f, 4.5f, 0f, 90f);
            kit.Add("Tanque_Vertical", -6.5f, 10.2f, 0f);
            kit.AddLamp(-9f, -10f, -2f, 0f);
            kit.AddLamp(14f, -8f, 9f, 2f);
            return kit;
        }

        /// <summary>Variante B: hangar de cristal, módulo de dos plantas y torre.</summary>
        public static BaseKit CreateLargeB()
        {
            var kit = new BaseKit(1f, 2f);
            kit.AddBlock(-9f, 0f, 1f, 3, 3, Smooth, Pillar, true, Posts, Posts, Truss);
            kit.Replace(Smooth, "Ind_Pared_Ventana", -1.5f, 0f, 1f, 0f);
            kit.Replace(Smooth, "Ind_Pared_Ventana", -1.5f, 0f, 4f, 0f);
            kit.Replace(Smooth, "Ind_Pared_Ventana", -9f, 4.5f, 4f, 270f);
            kit.Add("Chimenea_Grande", -7f, 2.4f, 10f);
            kit.Add("Chimenea_Grande", -7f, 5.8f, 10f);
            kit.Add("Chimenea_Fina", -3.4f, 7.8f, 10f);
            kit.Add("Chimenea_Fina", -2.1f, 7.2f, 10f);
            kit.Add("Unidad_Clima", -3.4f, 2.4f, 10f);
            kit.Add("Unidad_Clima", -3.2f, 4.4f, 10f);

            kit.Replace(Smooth, "Ind_Pared_Conector", -4.5f, 0f, 4f, 0f);
            kit.Add("Corredor_Collar_Amarillo", -4.5f, 0f, 4f, 270f);
            kit.AddCorridor("Corredor_Recto_Ojos", -4.5f, -1.5f, 4f, 90f);
            kit.AddHab(-4.5f, -6f, 2, Dome);
            kit.SetFace("Conector", -4.5f, -6f, 1, 180f);
            kit.SetFace("Ventana", -4.5f, -6f, 1, 45f);
            kit.SetFace("Conector", -4.5f, -6f, 0, 90f);
            kit.AddCorridor("Corredor_Recto_Claraboya", 0f, -6f, 1f, 0f);
            kit.AddCorridorEnd("Corredor_Mirador", 1.5f, -6f, 1f, 0f, 1.3f);
            kit.Add("Corredor_Pata", -0.6f, -6f, 0f);
            kit.Add("Corredor_Pata", 1f, -6f, 0f);
            kit.AddEntrance(-4.5f, -6f, true);
            kit.AddStairs(-4.5f, -12f);

            kit.AddGlassHangar(0f, 4.5f, 90f, 3);
            kit.AddDock(0f, 4.5f, 90f, 5, true);
            kit.Add("Contenedor", 1.6f, 3.4f, 0f, 85f);
            kit.Add("Jaula_Carga", 1.8f, 6.2f, 0f, 5f);
            kit.Add("Caja_Azul", 3.7f, 6.4f, 0f, 20f);
            kit.Add("Caja_Azul", 5f, -3.2f, 0f, 10f);
            kit.Add("Caja_Madera_Muelle", 6.6f, -3.9f, 0f, 345f);

            kit.AddTower(-3f, 13.5f);
            AddTowerDuct(kit, -3f);
            kit.AddWallPipe(-1.5f, 13.5f, 0f, 0f, 5.25f);
            kit.Add("Tanque_Esferico", 4f, 13.2f, 0f);
            kit.Add("Tanque_Vertical", -10.8f, 7.5f, 0f, 270f);
            kit.AddLamp(-11f, -9.5f, -5f, 0f);
            kit.AddLamp(7f, -9f, 0f, 0f);
            return kit;
        }

        /// <summary>Variante C, con el bloque una planta más bajo y el muelle corto.</summary>
        public static BaseKit CreateMediumA()
        {
            var kit = new BaseKit(-0.5f, 0.5f);
            kit.AddBlock(-6f, 0f, 1f, 2, 4, Smooth, Pillar, true, Posts, Truss);
            kit.Add("Chimenea_Grande", -4.6f, 1.7f, 7f);
            kit.Add("Chimenea_Grande", -4.6f, 4.6f, 7f);
            kit.Add("Unidad_Clima", -1.7f, 2.6f, 7f);
            kit.Add("Torre_Tramo_Medio", -3f, 9.4f, 7f, 90f);
            kit.Add("Torre_Cabina", -3f, 9.4f, 8.5f);
            kit.Add("Antena_Corta", -3.8f, 8.9f, 11f);
            kit.Add("Antena_Mastil", -3.9f, 9.9f, 11f);
            kit.Add("Antena_Parabolica", -2.4f, 9.9f, 11f, 40f);

            kit.AddHab(-4.5f, -6f, 3, Dome);
            for (var floor = 0; floor < 2; floor++)
            {
                var z = BaseKit.Ground + floor * BaseKit.Cell;
                kit.Replace(Smooth, "Ind_Pared_Conector", -4.5f, 0f, z, 0f);
                kit.AddCorridor("Corredor_Tubular", -4.5f, -1.5f, z, 90f);
                kit.SetFace("Conector", -4.5f, -6f, floor, 180f);
            }

            kit.SetFace("Ventana", -4.5f, -6f, 2, 45f);
            kit.SetFace("Ciega", -4.5f, -6f, 0, 90f);
            kit.AddWallPipe(-1.45f, -6.45f, 0f, 0f, 2.25f);
            kit.AddWallPipe(-1.45f, -5.45f, 0f, 0f, 2.25f);
            kit.AddEntrance(-4.5f, -6f, false);
            kit.Add("Escala_1m", -4.5f, -12f, 0f);

            kit.AddHangar(0f, 4.5f, 90f, "Hangar_Tramo_Ventanas", "Hangar_Tramo_Ciego");
            kit.AddDock(0f, 4.5f, 90f, 3, false);
            kit.Add("Bandeja_Tanques", 3.4f, 4.5f, 5.5f, 90f);
            kit.Add("Tanque_Bola", 3.4f, 3.55f, 5.6f);
            kit.Add("Tanque_Bola", 3.4f, 5.45f, 5.6f);
            kit.AddWallPipe(1.2f, 0f, 270f, 0f, 2.25f);
            kit.AddWallPipe(2.6f, 0f, 270f, 0f, 2.25f);
            kit.Add("Cuadro_Electrico", 3.9f, 0f, 2.2f);
            kit.Add("Jaula_Carga", 1.6f, 3.2f, 0f, 5f);
            kit.Add("Contenedor", 1.6f, 6f, 0f, 80f);

            kit.AddCrane(4.2f, 11.5f, 0f, "Grua_Mastil_Celosia", 2, 340f);
            kit.Add("Tanque_Esferico", -8.2f, 7f, 0f);
            kit.AddLamp(-10f, -7f, -5f, 0f);
            kit.AddLamp(5f, -9f, -3f, -2f);
            return kit;
        }

        /// <summary>Variante D: bloque gris con pasarela, grúa en la azotea y un módulo a cada lado.</summary>
        public static BaseKit CreateMediumB()
        {
            var kit = new BaseKit(0f, 4f);
            kit.AddBlock(-4.5f, 0f, 1f, 3, 3, Gray, WhiteCorner, false, null, null);
            kit.Replace(Gray, "Ind_Pared_Gris_Ventana", 4.5f, 1.5f, 4f, 90f);
            kit.Replace(Gray, "Ind_Pared_Gris_Ventana", -4.5f, 7.5f, 4f, 270f);
            kit.Replace(Gray, "Ind_Pared_Gris_Ventana", 0f, 9f, 4f, 180f);
            foreach (var x in new[] { -3f, 0f, 3f })
            {
                kit.Replace(Gray, "Ind_Talud", x, 9f, 1f, 180f);
            }

            kit.Replace(Gray, "Ind_Talud", -4.5f, 1.5f, 1f, 270f);
            kit.Replace(Gray, "Ind_Talud", -4.5f, 7.5f, 1f, 270f);
            kit.Replace(WhiteCorner, "Ind_Talud_Esquina", -4.5f, 9f, 1f, 0f, 180f);

            kit.AddBlock(-3f, 1.5f, 7f, 2, 2, Smooth, WhiteCorner, true, new string[] { null });
            kit.Replace(Smooth, "Ind_Pared_Ventana", 3f, 6f, 7f, 90f);
            AddWalkway(kit);
            kit.Add("Jaula_Carga", -3f, 0.4f, 7f);
            kit.Add("Jaula_Carga", -0.8f, 0.4f, 7f);
            kit.Add("Chimenea_Media", -1.7f, 3f, 10f);
            kit.Add("Chimenea_Media", -1.7f, 5.9f, 10f);
            kit.Add("Unidad_Clima", 1.2f, 2.6f, 10f);
            kit.Add("Unidad_Clima", 1.2f, 4f, 10f);
            kit.AddCrane(1.9f, 6.3f, 10f, null, 0, 15f);
            kit.AddWallPipe(1.6f, 1.5f, 270f, 7f, 2.25f);
            kit.AddWallPipe(3f, 2.2f, 0f, 7f, 2.25f);
            kit.AddWallPipe(3f, 3.3f, 0f, 7f, 2.25f);

            kit.AddHangar(0f, 0f, 0f, "Hangar_Tramo_Ventanas");
            kit.AddDock(0f, 0f, 0f, 2, false);
            kit.Add("Jaula_Carga", -1.6f, -1.4f, 0f, 6f);
            kit.Add("Contenedor", 1.5f, -1.2f, 0f, 355f);

            kit.Add("Corredor_Collar", 4.5f, 7.5f, 1f);
            kit.AddCorridor("Corredor_Recto_Ojos", 6f, 7.5f, 1f, 0f);
            kit.AddHab(10.5f, 7.5f, 1, Dome);
            kit.SetFace("Conector", 10.5f, 7.5f, 0, 270f);
            kit.SetFace("Ventana", 10.5f, 7.5f, 0, 45f);
            kit.AddEntrance(10.5f, 7.5f, false, false);
            kit.AddStairs(10.5f, 1.5f);

            // La plataforma sigue hasta el bloque.
            kit.Add("Plataforma_3x1_5", 8.25f, 3f, 1f, 90f);
            kit.Add("Plataforma_3x3", 6f, 1.5f, 1f);
            kit.Add("Plataforma_3x3", 6f, 4.5f, 1f);
            kit.Add("Barandilla_3m", 6f, 0f, 1f);
            kit.Add("Barandilla_1_5m", 7.5f, 0.75f, 1f, 90f);
            kit.Add("Barandilla_1_5m", 8.25f, 1.5f, 1f);
            foreach (var y in new[] { 1.5f, 4.5f })
            {
                kit.Add("Soporte_Bajo", 7.3f, y, 0f, 90f);
                kit.Add("Soporte_Bajo", 5.2f, y, 0f, 90f);
            }

            kit.AddWallPipe(4.5f, 2.7f, 0f, 1f, 4.5f);
            kit.AddWallPipe(4.5f, 4.4f, 0f, 1f, 4.5f);
            kit.Add("Cuadro_Electrico", 4.5f, 1f, 2.3f, 90f);

            kit.Add("Corredor_Collar", -4.5f, 4.5f, 1f, 180f);
            kit.AddCorridor("Corredor_Recto_Ciego", -6f, 4.5f, 1f, 0f);
            kit.AddHab(-10.5f, 4.5f, 1, FlatRoof);
            kit.SetFace("Conector", -10.5f, 4.5f, 0, 90f);
            kit.SetFace("Ventana", -10.5f, 4.5f, 0, 0f);
            kit.AddLamp(-9f, -4.5f, -4f, 3f);
            kit.AddLamp(9f, -5f, 8f, 4f);
            return kit;
        }

        /// <summary>Un módulo de dos plantas, un corredor con mirador y un tanque.</summary>
        public static BaseKit CreateSmallA()
        {
            var kit = new BaseKit(-1.3f, 0f);
            kit.AddHab(-2.5f, 1f, 2, Dome);
            kit.SetFace("Ventana", -2.5f, 1f, 1, 0f);
            kit.SetFace("Ventana", -2.5f, 1f, 1, 135f);
            kit.SetFace("Ventana", -2.5f, 1f, 1, 225f);
            kit.AddEntrance(-2.5f, 1f, false);
            kit.AddStairs(-2.5f, -5f);

            kit.SetFace("Conector", -2.5f, 1f, 0, 90f);
            kit.AddCorridor("Corredor_Recto_Claraboya", 2f, 1f, 1f, 0f);
            kit.AddCorridorEnd("Corredor_Mirador", 3.5f, 1f, 1f, 0f, 1.3f);
            kit.Add("Corredor_Pata", 1.2f, 1f, 0f);
            kit.Add("Corredor_Pata", 3f, 1f, 0f);

            kit.SetFace("Ciega", -2.5f, 1f, 0, 270f);
            kit.Add("Tubo_Brida", -5.6f, 1f, 2.35f, 180f);
            kit.Add("Tubo_1_5m", -5.6f, 1f, 2.35f, 180f);
            kit.Add("Tanque_Vertical", -7.8f, 1f, 0f);

            kit.SetFace("Ciega", -2.5f, 1f, 0, 180f);
            kit.AddWallPipe(-3f, 4.05f, 90f, 0f, 2.25f);
            kit.AddWallPipe(-2f, 4.05f, 90f, 0f, 2.25f);
            kit.Add("Bandeja_Tanques", 2.6f, 4.4f, 0f);
            kit.Add("Tanque_Bola", 1.65f, 4.4f, 0.1f);
            kit.Add("Tanque_Bola", 3.55f, 4.4f, 0.1f);
            kit.Add("Antena_Mastil", -4.4f, 2.2f, 7.04f);
            kit.Add("Antena_Corta", -4.1f, 2.7f, 7.04f);
            kit.Add("Caja_Azul", 1.2f, -2.6f, 0f, 15f);
            kit.Add("Caja_Madera_Muelle", 2.4f, -2.2f, 0f, 340f);
            kit.AddLamp(-8f, -6f, -3f, 1f);
            kit.AddLamp(4.5f, -6f, -1f, 1f);
            return kit;
        }

        /// <summary>Dos módulos en esquina, unidos por corredores y un nodo con mirador.</summary>
        public static BaseKit CreateSmallB()
        {
            var kit = new BaseKit(-0.5f, 3f);
            kit.AddHab(-4f, 0f, 1, Dome);
            kit.SetFace("Conector", -4f, 0f, 0, 90f);
            kit.SetFace("Ventana", -4f, 0f, 0, 315f);
            kit.AddEntrance(-4f, 0f, false);
            kit.AddStairs(-4f, -6f);

            kit.AddCorridor("Corredor_Recto_Ojos", 0.5f, 0f, 1f, 0f);
            kit.AddCorridor("Corredor_Nodo", 3.5f, 0f, 1f, 0f);
            kit.AddCorridorEnd("Corredor_Mirador", 3.5f, -1.5f, 1f, 270f, 1.3f);
            kit.AddCorridorEnd("Corredor_Tapa", 5f, 0f, 1f, 0f, 0.5f);
            kit.AddCorridor("Corredor_Recto_Claraboya", 3.5f, 3f, 1f, 90f);
            kit.Add("Corredor_Pata", 0.5f, 0f, 0f);
            kit.Add("Corredor_Pata", 3.5f, -0.9f, 0f, 90f);
            kit.Add("Corredor_Pata", 3.5f, 3f, 0f, 90f);

            kit.AddHab(3.5f, 7.5f, 2, FlatRoof);
            kit.SetFace("Conector", 3.5f, 7.5f, 0, 0f);
            kit.SetFace("Ventana", 3.5f, 7.5f, 1, 0f);
            kit.SetFace("Ventana", 3.5f, 7.5f, 1, 180f);
            kit.SetFace("Ciega", 3.5f, 7.5f, 0, 90f);
            kit.AddWallPipe(6.55f, 7f, 0f, 0f, 2.25f);
            kit.AddWallPipe(6.55f, 8f, 0f, 0f, 2.25f);
            kit.Add("Antena_Parabolica", 3.5f, 9.3f, 7.05f, 200f);
            kit.Add("Antena_Mastil", 5.4f, 7.9f, 7.04f);

            kit.Add("Tanque_Esferico", -3.4f, 6.8f, 0f);
            kit.Add("Caja_Azul", 0.2f, 2.6f, 0f, 12f);
            kit.Add("Caja_Madera_Muelle", -0.9f, 3.1f, 0f, 340f);
            kit.AddLamp(-9f, -4f, -3f, 1f);
            kit.AddLamp(4.5f, -6f, 0f, 1f);
            return kit;
        }

        static void AddTowerDuct(BaseKit kit, float x)
        {
            kit.Add("Ducto_Brida", x, 9f, 6.5f, 90f);
            kit.Add("Ducto_Recto", x, 10.5f, 6.5f, 90f);
            kit.Add("Ducto_Brida", x, 12f, 6.5f, 270f);
        }

        // Alrededor de la azotea del bloque gris.
        static void AddWalkway(BaseKit kit)
        {
            const float z = 7f;
            foreach (var step in new[] { -3f, 0f, 3f })
            {
                AddSection("Plataforma_3x1_5", step, -0.75f, 0f);
                AddSection("Plataforma_3x1_5", step, 9.75f, 180f);
                AddSection("Plataforma_3x1_5", 5.25f, step + 4.5f, 90f);
                AddSection("Plataforma_3x1_5", -5.25f, step + 4.5f, 270f);
                AddSection("Barandilla_3m", step, -1.5f, 0f);
                AddSection("Barandilla_3m", step, 10.5f, 180f);
                AddSection("Barandilla_3m", 6f, step + 4.5f, 90f);
                AddSection("Barandilla_3m", -6f, step + 4.5f, 270f);
                AddSection("Mensula", step, 0f, 0f);
                AddSection("Mensula", step, 9f, 180f);
                AddSection("Mensula", 4.5f, step + 4.5f, 90f);
                AddSection("Mensula", -4.5f, step + 4.5f, 270f);
            }

            foreach (var side in new[] { -1f, 1f })
            {
                var turn = side > 0f ? 90f : 270f;
                AddSection("Plataforma_1_5x1_5", side * 5.25f, -0.75f, 0f);
                AddSection("Plataforma_1_5x1_5", side * 5.25f, 9.75f, 0f);
                AddSection("Barandilla_1_5m", side * 5.25f, -1.5f, 0f);
                AddSection("Barandilla_1_5m", side * 5.25f, 10.5f, 180f);
                AddSection("Barandilla_1_5m", side * 6f, -0.75f, turn);
                AddSection("Barandilla_1_5m", side * 6f, 9.75f, turn);
            }

            void AddSection(string name, float x, float y, float turn) => kit.Add(name, x, y, z, turn);
        }
    }
}
