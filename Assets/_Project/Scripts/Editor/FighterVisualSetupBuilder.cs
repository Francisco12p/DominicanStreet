using System.IO;
using DominicanStreet.Combat;
using DominicanStreet.Core;
using DominicanStreet.Fighter;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DominicanStreet.EditorTools
{
    /// <summary>
    /// Convierte P1 (EL BARBU) y P2 (EL TIGUERE) de capsulas a los modelos 3D con
    /// Brawler Animations Sample, Martial Art Animations Sample y ParticlePack.
    /// Tambien crea copias de los materiales en URP/Lit para que no se vean rosas.
    /// </summary>
    public static class FighterVisualSetupBuilder
    {
        private const string BasePrefabPath = "Assets/Brawler Animations Sample/Prefabs/Base.prefab";
        private const string OrigMatFolder = "Assets/Brawler Animations Sample/Models/Armature/Materials";
        private const string BrawlerAnimFolder = "Assets/Brawler Animations Sample/Animations";
        private const string MartialAnimFolder = "Assets/Martial Art Animations Sample/Animations";

        private const string MaterialsOutFolder = "Assets/_Project/Art/Materials/Fighters";
        private const string AnimatorsOutFolder = "Assets/_Project/Art/Animations";

        private const string LightVfxPath = "Assets/UnityTechnologies/ParticlePack/EffectExamples/Misc Effects/Prefabs/SparksEffect.prefab";
        private const string HeavyVfxPath = "Assets/UnityTechnologies/ParticlePack/EffectExamples/Fire & Explosion Effects/Prefabs/TinyExplosion.prefab";
        private const string BlockVfxPath = "Assets/UnityTechnologies/ParticlePack/EffectExamples/Misc Effects/Prefabs/ElectricalSparks.prefab";

        [MenuItem("DominicanStreet/Aplicar Modelos y Efectos (P1/P2)")]
        public static void ApplyModelsAndVfx()
        {
            EnsureFolder("Assets/_Project/Art/Materials");
            EnsureFolder(MaterialsOutFolder);
            EnsureFolder(AnimatorsOutFolder);

            GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefabPath);
            if (basePrefab == null)
            {
                Debug.LogError($"[DominicanStreet] No se encontro el prefab base en: {BasePrefabPath}");
                return;
            }

            // 1. Crear materiales URP Lit para P1 y P2 (evita rosa en URP)
            Material[] p1Mats = BuildUrpMaterialSet("P1_Barbu", new Color(0.55f, 0.72f, 0.98f, 1f));
            Material[] p2Mats = BuildUrpMaterialSet("P2_Tiguere", new Color(0.98f, 0.60f, 0.42f, 1f));

            // 2. Crear AnimatorControllers diferenciados
            AnimatorController p1Controller = BuildBrawlerController($"{AnimatorsOutFolder}/AC_Barbu_Brawler.controller");
            AnimatorController p2Controller = BuildMartialController($"{AnimatorsOutFolder}/AC_Tiguere_Martial.controller");

            AssetDatabase.SaveAssets();

            // 3. Buscar P1 y P2 en la escena
            FighterMotor[] motors = Object.FindObjectsByType<FighterMotor>(FindObjectsSortMode.None);
            FighterMotor p1Motor = FindMotor(motors, "P1", "p1");
            FighterMotor p2Motor = FindMotor(motors, "P2", "p2");

            if (p1Motor == null || p2Motor == null)
            {
                Debug.LogError("[DominicanStreet] No se encontraron los GameObjects P1 y P2 con FighterMotor en la escena actual.");
                return;
            }

            SetupFighterVisual(p1Motor, basePrefab, p1Controller, p1Mats, "Model_Barbu");
            SetupFighterVisual(p2Motor, basePrefab, p2Controller, p2Mats, "Model_Tiguere");

            // 4. Configurar CombatVfxSpawner en SimulationRoot
            SimulationClock clock = Object.FindFirstObjectByType<SimulationClock>();
            GameObject simRoot = clock != null ? clock.gameObject : null;
            if (simRoot != null)
            {
                CombatVfxSpawner spawner = simRoot.GetComponent<CombatVfxSpawner>();
                if (spawner == null)
                {
                    spawner = simRoot.AddComponent<CombatVfxSpawner>();
                }

                SerializedObject so = new SerializedObject(spawner);
                so.FindProperty("player1Combat").objectReferenceValue = p1Motor.GetComponent<FighterCombat>();
                so.FindProperty("player2Combat").objectReferenceValue = p2Motor.GetComponent<FighterCombat>();
                so.FindProperty("lightHitVfxPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(LightVfxPath);
                so.FindProperty("heavyHitVfxPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(HeavyVfxPath);
                so.FindProperty("blockVfxPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(BlockVfxPath);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(p1Motor.gameObject.scene);
            Debug.Log("[DominicanStreet] Modelos 3D, animaciones (Brawler / Martial Art) y efectos (ParticlePack) aplicados. Guarda la escena con Ctrl+S.");
        }

        private static void SetupFighterVisual(
            FighterMotor motor,
            GameObject basePrefab,
            RuntimeAnimatorController controller,
            Material[] urpMaterials,
            string modelObjectName)
        {
            Transform fighterTransform = motor.transform;

            // Desactivar la capsula visual anterior sin borrarla por si quieres volver atras
            Transform oldCapsule = fighterTransform.Find("Visual");
            if (oldCapsule != null)
            {
                oldCapsule.gameObject.SetActive(false);
            }

            FighterVisualPlaceholder oldPlaceholder = motor.GetComponent<FighterVisualPlaceholder>();
            if (oldPlaceholder != null)
            {
                oldPlaceholder.enabled = false;
            }

            // Reemplazar si ya existia un modelo previo creado por este script
            Transform existingModel = fighterTransform.Find(modelObjectName);
            if (existingModel != null)
            {
                Object.DestroyImmediate(existingModel.gameObject);
            }

            GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab, fighterTransform);
            modelInstance.name = modelObjectName;
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.Euler(0f, motor.Facing >= 0 ? 90f : -90f, 0f);
            modelInstance.transform.localScale = Vector3.one;

            // Quitar scripts de demo del prefab (DisplayAnimation) que lanzan errores si no tienen clip asignado
            MonoBehaviour[] allBehaviours = modelInstance.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < allBehaviours.Length; i++)
            {
                if (allBehaviours[i] != null && allBehaviours[i].GetType().Name == "DisplayAnimation")
                {
                    Object.DestroyImmediate(allBehaviours[i]);
                }
            }

            // Aplicar materiales URP Lit en todos los SkinnedMeshRenderer / MeshRenderer
            Renderer[] renderers = modelInstance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] current = renderers[i].sharedMaterials;
                Material[] updated = new Material[current.Length];
                for (int m = 0; m < current.Length; m++)
                {
                    updated[m] = MatchMaterial(current[m], urpMaterials);
                }
                renderers[i].sharedMaterials = updated;
            }

            // Configurar Animator
            Animator animator = modelInstance.GetComponentInChildren<Animator>(true);
            if (animator == null)
            {
                animator = modelInstance.AddComponent<Animator>();
            }
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            // Conectar FighterAnimatorBridge
            FighterAnimatorBridge bridge = motor.GetComponent<FighterAnimatorBridge>();
            if (bridge == null)
            {
                bridge = motor.gameObject.AddComponent<FighterAnimatorBridge>();
            }

            SerializedObject bso = new SerializedObject(bridge);
            bso.FindProperty("motor").objectReferenceValue = motor;
            bso.FindProperty("combat").objectReferenceValue = motor.GetComponent<FighterCombat>();
            bso.FindProperty("animator").objectReferenceValue = animator;
            bso.FindProperty("modelRoot").objectReferenceValue = modelInstance.transform;
            bso.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Material MatchMaterial(Material original, Material[] urpMaterials)
        {
            if (original == null) return urpMaterials[1];
            string n = original.name.ToLowerInvariant();
            if (n.Contains("arm")) return urpMaterials[0];
            if (n.Contains("leg")) return urpMaterials[2];
            return urpMaterials[1];
        }

        private static Material[] BuildUrpMaterialSet(string prefix, Color tint)
        {
            string[] partNames = { "Arms", "Body", "Legs" };
            Material[] result = new Material[partNames.Length];

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                Debug.LogError("[DominicanStreet] No se encontro el shader 'Universal Render Pipeline/Lit'.");
                return result;
            }

            for (int i = 0; i < partNames.Length; i++)
            {
                string part = partNames[i];
                string origPath = $"{OrigMatFolder}/M_Armature_{part}.mat";
                string outPath = $"{MaterialsOutFolder}/M_{prefix}_{part}_URP.mat";

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(outPath);
                if (mat == null)
                {
                    mat = new Material(urpLit);
                    AssetDatabase.CreateAsset(mat, outPath);
                }
                else
                {
                    mat.shader = urpLit;
                }

                Material orig = AssetDatabase.LoadAssetAtPath<Material>(origPath);
                if (orig != null)
                {
                    Texture baseTex = orig.HasProperty("_BaseMap") ? orig.GetTexture("_BaseMap") : null;
                    if (baseTex == null && orig.HasProperty("_MainTex")) baseTex = orig.GetTexture("_MainTex");
                    Texture bumpTex = orig.HasProperty("_BumpMap") ? orig.GetTexture("_BumpMap") : null;
                    Texture metalTex = orig.HasProperty("_MetallicGlossMap") ? orig.GetTexture("_MetallicGlossMap") : null;

                    if (baseTex != null) mat.SetTexture("_BaseMap", baseTex);
                    if (bumpTex != null)
                    {
                        mat.SetTexture("_BumpMap", bumpTex);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                    if (metalTex != null)
                    {
                        mat.SetTexture("_MetallicGlossMap", metalTex);
                        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    }
                }

                // Tinte distinto para diferenciar P1 y P2 con facilidad
                Color appliedTint = part == "Body" ? tint : Color.Lerp(Color.white, tint, 0.35f);
                mat.SetColor("_BaseColor", appliedTint);
                mat.SetFloat("_Smoothness", 0.35f);
                EditorUtility.SetDirty(mat);
                result[i] = mat;
            }

            return result;
        }

        private static AnimatorController BuildBrawlerController(string path)
        {
            AnimatorController controller = CreateOrResetController(path);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState idle = AddState(sm, "Idle", LoadClip($"{BrawlerAnimFolder}/Fight_Idle.fbx"));
            sm.defaultState = idle;

            AddState(sm, "Walk_F", LoadClip($"{BrawlerAnimFolder}/Walk_F.fbx"));
            AddState(sm, "Walk_B", LoadClip($"{BrawlerAnimFolder}/Walk_B.fbx"));
            AddState(sm, "Guard", LoadClip($"{BrawlerAnimFolder}/Guard_Idle.fbx"));
            AddState(sm, "Guard_Hit", LoadClip($"{BrawlerAnimFolder}/Guard_Hit.fbx"));
            AddState(sm, "Hit", LoadClip($"{BrawlerAnimFolder}/Hit_F.fbx"));
            AddState(sm, "KO", LoadClip($"{MartialAnimFolder}/Knock_A.fbx"));
            AddState(sm, "Atk_LP", LoadClip($"{BrawlerAnimFolder}/Atk_P_1.fbx"));
            AddState(sm, "Atk_HP", LoadClip($"{BrawlerAnimFolder}/Atk_P_2.fbx"));
            AddState(sm, "Atk_LK", LoadClip($"{BrawlerAnimFolder}/Atk_K_1.fbx"));
            AddState(sm, "Atk_HK", LoadClip($"{BrawlerAnimFolder}/Atk_K_2.fbx"));

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimatorController BuildMartialController(string path)
        {
            AnimatorController controller = CreateOrResetController(path);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState idle = AddState(sm, "Idle", LoadClip($"{MartialAnimFolder}/Fight_Idle.fbx"));
            sm.defaultState = idle;

            AddState(sm, "Walk_F", LoadClip($"{MartialAnimFolder}/Walk_F.fbx"));
            AddState(sm, "Walk_B", LoadClip($"{MartialAnimFolder}/Walk_B.fbx"));
            AddState(sm, "Guard", LoadClip($"{MartialAnimFolder}/Guard_Idle.fbx"));
            AddState(sm, "Hit", LoadClip($"{MartialAnimFolder}/Hit_A.fbx"));
            AddState(sm, "KO", LoadClip($"{MartialAnimFolder}/Knock_A.fbx"));
            AddState(sm, "Atk_LP", LoadClip($"{MartialAnimFolder}/Atk_P_1.fbx"));
            AddState(sm, "Atk_HP", LoadClip($"{MartialAnimFolder}/Atk_P_3.fbx"));
            AddState(sm, "Atk_LK", LoadClip($"{MartialAnimFolder}/Atk_K_1.fbx"));
            AddState(sm, "Atk_HK", LoadClip($"{MartialAnimFolder}/Atk_K_3.fbx"));

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimatorController CreateOrResetController(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null)
            {
                AssetDatabase.DeleteAsset(path);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("MoveState", AnimatorControllerParameterType.Int);
            controller.AddParameter("IsBlocking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsHitstun", AnimatorControllerParameterType.Bool);
            return controller;
        }

        private static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip)
        {
            AnimatorState state = sm.AddState(name);
            state.motion = clip;
            return state;
        }

        private static AnimationClip LoadClip(string fbxPath)
        {
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }

            Debug.LogWarning($"[DominicanStreet] No se encontro AnimationClip en: {fbxPath}");
            return null;
        }

        private static FighterMotor FindMotor(FighterMotor[] motors, string a, string b)
        {
            for (int i = 0; i < motors.Length; i++)
            {
                if (motors[i].name == a || motors[i].name == b) return motors[i];
            }
            return null;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
