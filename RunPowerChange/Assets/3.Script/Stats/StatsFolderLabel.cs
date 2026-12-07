using UnityEngine;
using UnityEngine.UI;

// 설정창에 관람 통계 CSV 폴더 경로를 보여 준다 (현장에서 파일을 찾아 가져갈 때).
[RequireComponent(typeof(Text))]
public class StatsFolderLabel : MonoBehaviour
{
    private void OnEnable()
    {
        GetComponent<Text>().text = $"관람 통계 폴더: {StatsRecorder.Folder}";
    }
}
