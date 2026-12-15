using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace ColiseumGame.EditorTools
{
    public static partial class PrototypeBuilder
    {
        // Обновляет только геометрию проходов, сохраняя оформление и остальные префабы.
        public static void UpdateArenaLayout()
        {
            const string env = PrefabDir + "/Environment/";
            using (var scope = new PrefabUtility.EditPrefabContentsScope(env + "Coliseum.prefab"))
            {
                var ramps = scope.prefabContentsRoot.transform.Find("Ramps");
                for (int i = 0; i < ArchAngles.Length; i++)
                {
                    float a = ArchAngles[i];
                    Align(ramps.Find($"Ramp_T2_T1_{i}"), a + StairT2Offset, Tier1R, Tier2Y);
                    Align(ramps.Find($"Ramp_T1_Arena_{i}"), a + StairT1Offset, ArenaR, Tier1Y);
                }
            }
            var routes = BuildRoutes();
            PrefabUtility.SaveAsPrefabAsset(routes, env + "Routes.prefab");
            Object.DestroyImmediate(routes);
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var spots = GameObject.Find("BarricadeSpots").transform;
            int k = 0;
            foreach (var (pos, rot) in BarricadeSpotPoses())
            {
                var spot = spots.GetChild(k++);
                spot.SetPositionAndRotation(pos, rot);
                PrefabUtility.RecordPrefabInstancePropertyModifications(spot);
            }
            var surface = Object.FindObjectOfType<NavMeshSurface>();
            var original = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath);
            surface.BuildNavMesh();
            var baked = surface.navMeshData;
            surface.RemoveData();
            EditorUtility.CopySerialized(baked, original);
            EditorUtility.SetDirty(original);
            surface.navMeshData = original;
            surface.AddData();
            PrefabUtility.RecordPrefabInstancePropertyModifications(surface);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            ValidatePaths();
        }

        static void Align(Transform ramp, float angle, float radius, float height)
        {
            var top = BuilderUtil.Polar(radius, angle, height);
            var bottom = BuilderUtil.Polar(radius - StairRun, angle, height - Tier1Y);
            var rotation = Quaternion.LookRotation(top - bottom);
            ramp.SetPositionAndRotation((top + bottom) * .5f - rotation * Vector3.up * .2f, rotation);
        }

        public static void ValidatePaths()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var routes = Object.FindObjectsOfType<Route>();
            if (routes.Length != 8) throw new System.Exception("Expected eight routes");
            var path = new UnityEngine.AI.NavMeshPath();
            foreach (var route in routes)
            {
                Vector3 last = Vector3.zero;
                for (int i = 0; i <= route.Count; i++)
                {
                    // Портал вырезает из NavMesh круг радиусом 2 м. Идём к границе атаки.
                    var p = i == route.Count ? last.normalized * 2.8f : route.GetPoint(i);
                    if (!NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas) ||
                        (i > 0 && (!NavMesh.CalculatePath(last, hit.position, NavMesh.AllAreas, path)
                                   || path.status != NavMeshPathStatus.PathComplete)))
                        throw new System.Exception($"Broken path {route.name} at {i} {p}");
                    last = hit.position;
                }
            }
            Debug.Log("ARENA_OK: 8 routes connected to portal");
        }
    }
}
