using UnityEditor;
using UnityEngine;
using static ColiseumGame.EditorTools.BuilderUtil;

namespace ColiseumGame.EditorTools
{
    public static partial class PrototypeBuilder
    {
        public static void RefreshTowerDetails()
        {
            foreach (string type in new[] { "Obelisk", "Brazier", "Sanctuary", "Scorpion" })
            {
                using var scope = new PrefabUtility.EditPrefabContentsScope(PrefabDir + "/Towers/Tower_" + type + ".prefab");
                AddDetails(scope.prefabContentsRoot.transform, type);
            }
        }

        static void AddDetails(Transform root, string type)
        {
            Material Mat(string key) => AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_{key}.mat");
            var gold = Mat("EM_Gold");
            var bronze = Mat("EM_Bronze");
            var dark = Mat("StoneDark");
            var parent = type == "Scorpion" ? root.Find("Head") : root;
            var old = parent.Find("Ornaments");
            if (old) Object.DestroyImmediate(old.gameObject);
            var t = Empty("Ornaments", parent, Vector3.zero);
            void Disc(string name, float y, float diameter, float height, Material mat) =>
                Prim(PrimitiveType.Cylinder, name, t, Vector3.up * y, new Vector3(diameter, height / 2, diameter), mat);

            switch (type)
            {
                case "Obelisk":
                    Disc("Plinth", .66f, 1.36f, .14f, bronze);
                    Disc("Crown", 3.64f, 1.15f, .18f, gold);
                    var crystal = Mat("TowerObeliskCrystal");
                    for (int i = 0; i < 4; i++)
                    {
                        var rot = Quaternion.Euler(0, i * 90 + 45, 0);
                        Box("Inlay", t, rot * new Vector3(0,2.1f,.354f), new Vector3(.075f,2.6f,.03f), crystal, false, rot);
                        Box("Prong", t, rot * new Vector3(0,3.98f,.54f), new Vector3(.14f,.72f,.13f), bronze, false, rot * Quaternion.Euler(12,0,0));
                    }
                    break;
                case "Brazier":
                    Disc("Foot", .1f, 1.52f, .18f, dark);
                    Disc("Lip", 1.21f, 1.54f, .12f, gold);
                    Disc("Band", .72f, 1.3f, .14f, bronze);
                    for (int i = 0; i < 6; i++)
                    {
                        var rot = Quaternion.Euler(0, 60 * i, 0);
                        Box("Clasp", t, rot * new Vector3(0,1.05f,.69f), new Vector3(.14f,.76f,.14f), bronze, false, rot * Quaternion.Euler(15,0,0));
                        Prim(PrimitiveType.Sphere, "Flame", t, rot * new Vector3(0,1.53f,.31f),
                            new Vector3(.26f, i % 2 == 0 ? 1.16f : .76f,.27f), Mat("Explosion"), false, rot * Quaternion.Euler(-16,0,0));
                    }
                    break;
                case "Sanctuary":
                    Disc("Dais", .37f, 1.25f, .18f, bronze);
                    Disc("Halo", .48f, .9f, .06f, Mat("TowerSanctuaryOrb"));
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 corner = Quaternion.Euler(0, i * 90 + 45, 0) * Vector3.forward * .85f;
                        foreach (float y in new[] {.38f, 2.15f})
                            Prim(PrimitiveType.Cylinder, "Capital", t, corner + Vector3.up * y, new Vector3(.44f,.09f,.44f), gold);
                    }
                    Box("Cornice", t, Vector3.up * 2.52f, new Vector3(2.32f,.11f,2.32f), bronze);
                    Box("Attic", t, Vector3.up * 2.65f, new Vector3(1.82f,.16f,1.82f), dark);
                    Disc("Finial", 2.8f, 1.12f, .15f, gold);
                    break;
                case "Scorpion":
                    Disc("Pivot", -.24f, 1.17f, .32f, bronze);
                    foreach (int side in new[] {-1,1})
                    {
                        Box("Trim", t, new Vector3(.16f * side,0,0), new Vector3(.045f,.17f,2.15f), gold);
                        Prim(PrimitiveType.Cylinder, "Hub", t, new Vector3(side * .87f,0,.6f), new Vector3(.34f,.23f,.34f), bronze);
                        Prim(PrimitiveType.Cylinder, "Cap", t, new Vector3(side * .87f,.24f,.6f), new Vector3(.23f,.04f,.23f), gold);
                    }
                    break;
            }
        }
    }
}
