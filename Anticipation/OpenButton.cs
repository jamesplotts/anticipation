using System.Collections;
using UI;
using UI.Tooltips;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Anticipation
{
    // An hourglass button in the top-right row (Company, Roster, Switch List...), cloned from
    // the Switch List button so it looks and fades like the rest. It is re-added whenever the
    // game builds a fresh top-right area, e.g. after loading another save.
    internal sealed class OpenButton : MonoBehaviour
    {
        private const string ButtonName = "Anticipation Button";
        private static OpenButton _instance;
        private static Sprite _icon;

        public static void Install()
        {
            if (_instance != null)
                return;
            var host = new GameObject("Anticipation");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<OpenButton>();
        }

        public static void Remove()
        {
            if (_instance == null)
                return;
            TopRightArea area = FindAnyObjectByType<TopRightArea>();
            Transform button = area == null ? null : FindDeep(area.transform, ButtonName);
            if (button != null)
                Destroy(button.gameObject);
            Destroy(_instance.gameObject);
            _instance = null;
        }

        private void Start() => StartCoroutine(Watch());

        private IEnumerator Watch()
        {
            var wait = new WaitForSecondsRealtime(1f);
            while (true)
            {
                TopRightArea area = FindAnyObjectByType<TopRightArea>();
                if (area != null && FindDeep(area.transform, ButtonName) == null)
                    Add(area);
                yield return wait;
            }
        }

        private static void Add(TopRightArea area)
        {
            Button template = null;
            foreach (Button button in area.GetComponentsInChildren<Button>(true))
            {
                if (button.onClick.GetPersistentEventCount() > 0 && button.onClick.GetPersistentMethodName(0) == nameof(TopRightArea.ClickedSwitchList))
                {
                    template = button;
                    break;
                }
            }
            if (template == null)
            {
                ModEntry.Log?.Error("Anticipation: couldn't find the Switch List button to put the hourglass beside.");
                _instance.StopAllCoroutines();
                return;
            }
            GameObject clone = Instantiate(template.gameObject, template.transform.parent, false);
            clone.name = ButtonName;
            clone.transform.SetSiblingIndex(template.transform.GetSiblingIndex() + 1);
            Button open = clone.GetComponent<Button>();
            // Persistent (Inspector) listeners can't be removed, so replace the whole event.
            open.onClick = new Button.ButtonClickedEvent();
            open.onClick.AddListener(new UnityAction(AnticipationWindow.Toggle));
            // The icon is the last image in the button: the button's own image when it has no
            // separate background, so the root can't be skipped.
            Image[] images = clone.GetComponentsInChildren<Image>(true);
            if (images.Length > 0)
            {
                Image icon = images[images.Length - 1];
                icon.sprite = Icon();
                icon.overrideSprite = null;
                icon.preserveAspect = true;
            }
            foreach (UITooltipProvider tip in clone.GetComponentsInChildren<UITooltipProvider>(true))
                tip.DynamicTooltipInfo = () => new TooltipInfo("Anticipation", "Cars off the railroad, and when to expect them back.");
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                    return child;
            }
            return null;
        }

        // An outlined hourglass drawn in the warm cream and thin line weight of the game's top-bar
        // icons (their colour is in their pictures, not the button's tint).
        private static Sprite Icon()
        {
            if (_icon != null)
                return _icon;
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // 4 x 4 samples a pixel for smooth edges. Texture rows run up; the drawing's run down.
                    int hits = 0;
                    for (int i = 0; i < 4; i++)
                    {
                        for (int j = 0; j < 4; j++)
                        {
                            float px = x + (i + 0.5f) / 4f, py = size - y - (j + 0.5f) / 4f;
                            if (Covered(px, py))
                                hits++;
                        }
                    }
                    pixels[y * size + x] = new Color32(208, 201, 188, (byte)(hits * 255 / 16));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            _icon = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _icon;
        }

        // Whether the point (x, y) on the 64 x 64 icon (y down) is solid: thin rounded caps at top
        // and bottom, hollow glass bulbs outlined at a uniform stroke width, and sand trickling from
        // the upper funnel onto a small mound in the lower bulb.
        private static bool Covered(float x, float y)
        {
            const float mid = 32f;
            const float topY = 8.5f, botY = 55.5f;
            const float capH = 2.7f, capR = capH * 0.5f, capHalf = 19.5f;
            const float stroke = 2.6f, halfStroke = stroke * 0.5f;
            const float bulbHalf = 15.5f, neckHalf = 3.1f;
            const float innerTop = topY + capR, innerBot = botY - capR;
            const float halfH = (innerBot - innerTop) * 0.5f;
            const float t0 = 0.08f, t1 = 0.72f;
            const float gap = 2.4f;

            float cx = Mathf.Clamp(x, mid - capHalf + capR, mid + capHalf - capR);
            float dxCap = x - cx;
            if (dxCap * dxCap + (y - topY) * (y - topY) <= capR * capR)
                return true;
            if (dxCap * dxCap + (y - botY) * (y - botY) <= capR * capR)
                return true;
            if (y < topY || y > botY)
                return false;

            float t = Mathf.Abs(y - mid) / halfH;
            float u = Mathf.Clamp01((t - t0) / (t1 - t0));
            float hw = neckHalf + (bulbHalf - neckHalf) * (u * u * (3f - 2f * u));
            float du = u > 0f && u < 1f ? 6f * u * (1f - u) : 0f;
            float slope = (bulbHalf - neckHalf) * du / ((t1 - t0) * halfH);
            float scale = Mathf.Sqrt(1f + slope * slope);
            float dx = Mathf.Abs(x - mid);
            if (Mathf.Abs(dx - hw) <= halfStroke * scale)
                return true;

            float inner = hw - halfStroke * scale;
            if (y <= innerTop || y >= innerBot || dx >= inner)
                return false;

            if (y >= mid - 11.5f && y <= mid - 2.2f && dx <= inner - gap)
                return true;
            if (y >= mid - 1.2f && y <= innerBot - 9f && dx <= 0.9f)
                return true;
            const float pileTop = innerBot - 10f, pileBot = innerBot - 2.2f;
            if (y >= pileTop && y <= pileBot)
            {
                float frac = (y - pileTop) / (pileBot - pileTop);
                if (dx <= frac * (bulbHalf - halfStroke - gap - 0.5f))
                    return true;
            }
            return false;
        }
    }
}
