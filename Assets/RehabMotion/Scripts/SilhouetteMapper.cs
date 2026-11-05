using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RehabMotion
{
    // Converte os alvos da silhueta (em coordenadas do sprite) para a imagem da camara,
    // usando o que realmente esta no ecra: o Image da silhueta (com Preserve Aspect) e o
    // RawImage da camara (que no telemovel vem rodado/espelhado). Assim funciona em
    // qualquer proporcao de ecra (portatil 16:9, telemovel vertical).
    // A distancia e medida em fracao da altura da silhueta no ecra.
    public class SilhouetteMapper
    {
        // Posicoes no sprite Silhueta_Humana.png (0..1, y para baixo)
        private static readonly Dictionary<int, Vector2> SpriteTargets = new Dictionary<int, Vector2>
        {
            { 11, new Vector2(0.32f, 0.235f) }, { 12, new Vector2(0.68f, 0.235f) },
            { 13, new Vector2(0.255f, 0.385f) }, { 14, new Vector2(0.745f, 0.385f) },
            { 23, new Vector2(0.42f, 0.50f) },  { 24, new Vector2(0.58f, 0.50f) },
        };

        private Image sil;
        private RawImage cam;
        private float nextSearch;
        private bool logged;

        private bool Resolve()
        {
            if (sil != null && cam != null && sil.isActiveAndEnabled && cam.isActiveAndEnabled && sil.sprite != null)
                return true;
            if (Time.unscaledTime < nextSearch) return false;
            nextSearch = Time.unscaledTime + 0.5f;

            sil = null; cam = null;
            foreach (Image im in Object.FindObjectsByType<Image>(FindObjectsSortMode.None))
                if (im.name == "Silhouette" && im.isActiveAndEnabled && im.sprite != null) { sil = im; break; }

            float best = 0f;
            foreach (RawImage ri in Object.FindObjectsByType<RawImage>(FindObjectsSortMode.None))
            {
                if (!ri.isActiveAndEnabled || ri.texture == null) continue;
                Rect r = ri.rectTransform.rect;
                float area = r.width * r.height;
                if (area > best) { best = area; cam = ri; }
            }
            return sil != null && cam != null;
        }

        private static Vector2 ToScreen(RectTransform rt, Vector2 local)
        {
            Vector3 w = rt.TransformPoint(new Vector3(local.x, local.y, 0f));
            Canvas c = rt.GetComponentInParent<Canvas>();
            Camera cm = (c != null && c.renderMode != RenderMode.ScreenSpaceOverlay) ? c.worldCamera : null;
            return RectTransformUtility.WorldToScreenPoint(cm, w);
        }

        private Vector2 SpriteToScreen(float sx, float sy)
        {
            RectTransform rt = sil.rectTransform;
            Rect r = rt.rect;
            Rect sr = sil.sprite.rect;
            float dw = r.width, dh = r.height;
            if (sil.preserveAspect)
            {
                float k = Mathf.Min(r.width / sr.width, r.height / sr.height);
                dw = sr.width * k; dh = sr.height * k;
            }
            Vector2 local = r.center + new Vector2((sx - 0.5f) * dw, (0.5f - sy) * dh);
            return ToScreen(rt, local);
        }

        // Devolve a distancia (fracao da altura da silhueta) entre o landmark e o alvo.
        public bool TryDistance(int landmarkIndex, Vector2 imageNorm, out float distance)
        {
            distance = 0f;
            // Sem espelho (ex.: camara traseira) a esquerda anatomica fica a direita no ecra
            int idx = PoseProvider.SwapApplied ? landmarkIndex : ((landmarkIndex % 2 == 1) ? landmarkIndex + 1 : landmarkIndex - 1);
            if (!SpriteTargets.TryGetValue(idx, out Vector2 st)) return false;
            if (!Resolve()) return false;

            Vector2 target = SpriteToScreen(st.x, st.y);
            float height = Vector2.Distance(SpriteToScreen(0.5f, 0f), SpriteToScreen(0.5f, 1f));
            if (height < 1f) return false;

            Rect cr = cam.rectTransform.rect;
            Vector2 local = new Vector2(cr.xMin + imageNorm.x * cr.width, cr.yMax - imageNorm.y * cr.height);
            Vector2 point = ToScreen(cam.rectTransform, local);

            distance = Vector2.Distance(point, target) / height;

            if (!logged)
            {
                logged = true;
                Debug.Log("SilhouetteMapper ativo: camara " + cam.name + " rot " + cam.rectTransform.eulerAngles.z.ToString("F0") +
                          " deg, uvRect " + cam.uvRect + ", ecra " + Screen.width + "x" + Screen.height);
            }
            return true;
        }
    }
}
