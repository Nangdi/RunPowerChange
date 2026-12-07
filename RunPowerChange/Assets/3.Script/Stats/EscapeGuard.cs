using UnityEngine;

// ESC를 여러 창이 함께 쓸 때 겹치지 않게 한다 (공통).
// 통계 화면처럼 ESC로 닫는 창이 열려 있으면 설정창은 그 ESC를 무시한다.
// 같은 프레임에 닫힌 경우도 막는다 (Update 순서와 상관없이).
public static class EscapeGuard
{
    private static int openCount;
    private static int consumedFrame = -1;

    // ESC로 닫는 창이 열리고 닫힐 때 알린다.
    public static void SetOpen(bool open) => openCount = Mathf.Max(0, openCount + (open ? 1 : -1));

    public static void Consume() => consumedFrame = Time.frameCount;

    // 설정창 등이 ESC를 처리하면 안 되는지
    public static bool Blocked => openCount > 0 || consumedFrame == Time.frameCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        openCount = 0;
        consumedFrame = -1;
    }
}
