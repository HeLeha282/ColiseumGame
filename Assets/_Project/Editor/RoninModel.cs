using UnityEditor;
using UnityEngine;
using static ColiseumGame.EditorTools.BuilderUtil;

namespace ColiseumGame.EditorTools
{
    public static partial class PrototypeBuilder
    {
        public static void InstallRoninAndCheck()
        {
            RefreshRonin();
            CheckArena();
        }

        public static void RefreshRonin()
        {
            using var scope = new PrefabUtility.EditPrefabContentsScope(PrefabDir + "/Player/Player.prefab");
            var root = scope.prefabContentsRoot;
            var body = root.transform.Find("Body");
            for (int i = body.childCount - 1; i >= 0; i--) Object.DestroyImmediate(body.GetChild(i).gameObject);
            BuildRonin(body);
            AssignArray(root.GetComponent<PlayerCameraController>(), "hideInFirstPerson", body.GetComponentsInChildren<Renderer>());
        }

        static void BuildRonin(Transform body)
        {
            Material Mat(string key) => AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M_{key}.mat");
            var black = Mat("EM_DarkFur");
            var red = Mat("EM_RedCloth");
            var gold = Mat("EM_Gold");
            var iron = Mat("Katana_Iron");
            var leather = Mat("EM_Leather");
            var cloth = Mat("TowerObelisk");
            var skin = Mat("EM_Skin");
            void Oval(Transform p, string name, Vector3 pos, Vector3 size, Material mat) =>
                Prim(PrimitiveType.Sphere, name, p, pos, size, mat);
            void Band(Transform p, string name, float y, Vector3 size, Material mat) =>
                Prim(PrimitiveType.Cylinder, name, p, Vector3.up * y, size, mat);

            var chest = Empty("Coat", body, Vector3.up * .86f);
            Oval(chest,"Tunic",new Vector3(0,.27f,0),new Vector3(.54f,.69f,.37f),cloth);
            for (int i = 0; i < 4; i++)
                Band(chest,"Lamellar",.15f + i*.083f,new Vector3(.51f+i*.022f,.036f,.39f),iron);
            Band(chest,"Obi",.075f,new Vector3(.55f,.061f,.415f),red);
            Band(chest,"Cord",.074f,new Vector3(.56f,.014f,.42f),gold);
            Band(chest,"Collar",.547f,new Vector3(.43f,.064f,.39f),red);
            Box("Scarf",chest,new Vector3(-.09f,.35f,-.21f),new Vector3(.14f,.51f,.044f),red,false,Quaternion.Euler(12,0,-23));
            Box("Crest",chest,new Vector3(.085f,.32f,-.20f),new Vector3(.1f,.1f,.02f),gold,false,Quaternion.Euler(0,0,45));
            Oval(chest,"Face",new Vector3(0,.747f,0),new Vector3(.32f,.39f,.32f),skin);
            Oval(chest,"Hair",new Vector3(0,.77f,-.065f),new Vector3(.36f,.42f,.31f),black);
            Oval(chest,"Mask",new Vector3(0,.688f,.055f),new Vector3(.335f,.2f,.285f),black);
            for (int i = 0; i < 5; i++)
            {
                float width = .91f - i*.15f;
                Band(chest,"Kasa",.827f+i*.042f,new Vector3(width,.023f,width),i == 0 ? gold : leather);
            }
            Band(chest,"Cap",1.046f,new Vector3(.16f,.018f,.16f),iron);
            foreach (int side in new[] {-1,1})
            {
                Box("Brow",chest,new Vector3(.065f*side,.775f,.143f),new Vector3(.078f,.02f,.028f),black,false,Quaternion.Euler(0,0,side*10));
                var leg = Empty(side < 0 ? "LeftLeg" : "RightLeg",body,new Vector3(side*.145f,.86f,0));
                Oval(leg,"Hakama",Vector3.down*.21f,new Vector3(.31f,.56f,.39f),cloth);
                Box("Skirt",leg,new Vector3(0,-.08f,-.185f),new Vector3(.266f,.34f,.06f),iron,false,Quaternion.Euler(12,0,0));
                Band(leg,"Boot",-.575f,new Vector3(.18f,.226f,.19f),black);
                Band(leg,"Wrap",-.48f,new Vector3(.19f,.032f,.2f),leather);
                Oval(leg,"Shoe",new Vector3(0,-.784f,.055f),new Vector3(.21f,.15f,.34f),iron);
                var arm = Empty(side < 0 ? "LeftArm" : "RightArm",chest,new Vector3(.324f*side,.45f,0));
                Oval(arm,"Sleeve",new Vector3(0,-.12f,.064f),new Vector3(.21f,.42f,.26f),cloth);
                for (int i = 0; i < 3; i++)
                    Box("Sode",arm,new Vector3(.046f*side,-.068f*i,0),new Vector3(.24f,.06f,.39f),i==0 ? gold : iron,false,Quaternion.Euler(0,0,-side*13));
                var wrist = Empty("Forearm",arm,new Vector3(0,-.235f,.12f));
                wrist.localRotation = Quaternion.Euler(side == 1 ? -124 : -48,0,0);
                Band(wrist,"Guard",-.155f,new Vector3(.155f,.17f,.17f),leather);
                Band(wrist,"Trim",-.26f,new Vector3(.165f,.02f,.18f),gold);
                Oval(wrist,"Glove",Vector3.down*.34f,Vector3.one*.175f,black);
            }
            if (!body.GetComponent<RoninStride>()) body.gameObject.AddComponent<RoninStride>();
        }
    }
}
