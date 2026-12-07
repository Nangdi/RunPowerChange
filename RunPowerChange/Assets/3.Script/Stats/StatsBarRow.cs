using TMPro;
using UnityEngine;

// 통계 화면 막대 한 줄: 이름 / 막대(Fill, 비율만큼 가로로 채움) / 값
public class StatsBarRow : MonoBehaviour
{
    [SerializeField] private TMP_Text labelText;
    [SerializeField] private RectTransform fill;
    [SerializeField] private TMP_Text valueText;

    // ratio 0~1
    public void Set(string label, float ratio, string value)
    {
        if (labelText != null) labelText.text = label;
        if (valueText != null) valueText.text = value;
        if (fill != null)
        {
            // 0이면 숨긴다 (둥근 9-slice 스프라이트는 폭 0이어도 테두리만큼 보이기 때문)
            fill.gameObject.SetActive(ratio > 0.001f);
            fill.anchorMin = new Vector2(0f, 0f);
            fill.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
        }
    }
}
