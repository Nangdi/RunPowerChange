using System;
using UnityEngine;
using UnityEngine.EventSystems;

// 운영자용 숨은 터치 구역 (투명 Image 위에 둔다). windowSeconds 안에 tapCount번 누르면 OnTriggered.
// 예: 화면 좌측 상단을 2초 안에 5번 → 통계 화면.
public class SecretTapZone : MonoBehaviour, IPointerDownHandler
{
    [SerializeField] private int tapCount = 5;
    [SerializeField] private float windowSeconds = 2f;

    public event Action OnTriggered;

    public int TapCount => tapCount;

    private int taps;
    private float firstTapTime;

    public void OnPointerDown(PointerEventData eventData)
    {
        float now = Time.unscaledTime;
        if (taps == 0 || now - firstTapTime > windowSeconds)
        {
            taps = 0;
            firstTapTime = now;
        }
        if (++taps < tapCount) return;
        taps = 0;
        OnTriggered?.Invoke();
    }
}
