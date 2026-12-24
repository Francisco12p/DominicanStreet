using UnityEngine;

namespace DominicanStreet.Combat
{
    /// <summary>
    /// Visualizador temporal en Game View para probar vida, fases de golpe (Startup/Active/Recovery),
    /// hurtboxes (verde) y hitboxes activas (rojo) sin depender de la pestana Gizmos.
    /// </summary>
    public class CombatDebugVisualizer : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private FighterCombat player1;
        [SerializeField] private FighterCombat player2;
        [SerializeField] private bool drawBoxesInGameView = true;

        private Texture2D _hurtboxTex;
        private Texture2D _hitstunTex;
        private Texture2D _blockstunTex;
        private Texture2D _hitboxTex;
        private GUIStyle _boxStyle;
        private GUIStyle _labelStyle;

        private void Awake()
        {
            _hurtboxTex = MakeSolidTexture(new Color(0.1f, 0.9f, 0.2f, 0.22f));
            _hitstunTex = MakeSolidTexture(new Color(1f, 0.85f, 0.1f, 0.35f));
            _blockstunTex = MakeSolidTexture(new Color(0.15f, 0.85f, 1f, 0.35f));
            _hitboxTex = MakeSolidTexture(new Color(1f, 0.15f, 0.15f, 0.45f));
        }

        private void OnDestroy()
        {
            if (_hurtboxTex != null) Destroy(_hurtboxTex);
            if (_hitstunTex != null) Destroy(_hitstunTex);
            if (_blockstunTex != null) Destroy(_blockstunTex);
            if (_hitboxTex != null) Destroy(_hitboxTex);
        }

        private void EnsureStyles()
        {
            if (_boxStyle != null)
            {
                return;
            }

            _boxStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 13,
                padding = new RectOffset(8, 8, 6, 6)
            };

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12
            };
        }

        private void OnGUI()
        {
            EnsureStyles();

            if (drawBoxesInGameView)
            {
                UnityEngine.Camera cam = UnityEngine.Camera.main;
                if (cam != null)
                {
                    DrawFighterBoxes(cam, player1);
                    DrawFighterBoxes(cam, player2);
                }
            }

            float width = 330f;
            float xRight = Screen.width - width - 16f;
            DrawFighterPanel("P1 Combate", player1, new Rect(16f, 236f, width, 116f));
            DrawFighterPanel("P2 Combate", player2, new Rect(xRight, 16f, width, 116f));

            var clock = player1 != null ? player1.Clock : (player2 != null ? player2.Clock : null);
            if (clock != null && clock.IsInHitstop)
            {
                GUI.Box(new Rect(Screen.width * 0.5f - 85f, 16f, 170f, 34f), $"HITSTOP ({clock.HitstopFramesRemaining}f)", _boxStyle);
            }
        }

        private void DrawFighterPanel(string title, FighterCombat combat, Rect rect)
        {
            GUI.Box(rect, title, _boxStyle);
            if (combat == null)
            {
                GUI.Label(new Rect(rect.x + 10, rect.y + 26, rect.width - 20, 20), "(sin asignar)", _labelStyle);
                return;
            }

            int hp = combat.Health != null ? combat.Health.CurrentHealth : 0;
            int maxHp = combat.Health != null ? combat.Health.MaxHealth : 100;
            string moveName = combat.CurrentMove != null ? combat.CurrentMove.moveName : "Ninguno";

            GUI.Label(new Rect(rect.x + 10, rect.y + 24, rect.width - 20, 20), $"HP: {hp}/{maxHp}   |   Fase: {combat.CurrentPhase} (f{combat.MoveFrame})", _labelStyle);
            string comboText = combat.ComboCount > 1 ? $"  |  Combo: x{combat.ComboCount}" : string.Empty;
            GUI.Label(new Rect(rect.x + 10, rect.y + 44, rect.width - 20, 20), $"Estado: {combat.State} ({combat.StunFramesRemaining}f){comboText}", _labelStyle);
            GUI.Label(new Rect(rect.x + 10, rect.y + 64, rect.width - 20, 20), $"Golpe: {moveName}", _labelStyle);
            GUI.Label(new Rect(rect.x + 10, rect.y + 84, rect.width - 20, 20), $"Ultimo impacto: {combat.LastEvent}", _labelStyle);
        }

        private void DrawFighterBoxes(UnityEngine.Camera cam, FighterCombat combat)
        {
            if (combat == null)
            {
                return;
            }

            Texture2D hurtTex = _hurtboxTex;
            if (combat.State == CombatState.Hitstun)
            {
                hurtTex = _hitstunTex;
            }
            else if (combat.State == CombatState.Blockstun)
            {
                hurtTex = _blockstunTex;
            }

            DrawWorldBox(cam, combat.GetHurtbox(), hurtTex);

            if (combat.HasActiveHitbox)
            {
                DrawWorldBox(cam, combat.ActiveHitbox, _hitboxTex);
            }
        }

        private static void DrawWorldBox(UnityEngine.Camera cam, CombatBox2D box, Texture2D texture)
        {
            Vector3 minScreen = cam.WorldToScreenPoint(new Vector3(box.MinX, box.MinY, 0f));
            Vector3 maxScreen = cam.WorldToScreenPoint(new Vector3(box.MaxX, box.MaxY, 0f));

            if (minScreen.z < 0f || maxScreen.z < 0f)
            {
                return;
            }

            float left = Mathf.Min(minScreen.x, maxScreen.x);
            float right = Mathf.Max(minScreen.x, maxScreen.x);
            float bottomGui = Screen.height - Mathf.Min(minScreen.y, maxScreen.y);
            float topGui = Screen.height - Mathf.Max(minScreen.y, maxScreen.y);

            Rect r = new Rect(left, topGui, right - left, bottomGui - topGui);
            GUI.DrawTexture(r, texture);
        }

        private static Texture2D MakeSolidTexture(Color color)
        {
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }
    }
}
