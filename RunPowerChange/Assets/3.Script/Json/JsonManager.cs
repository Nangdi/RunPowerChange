using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// 설정창(SettingsPanelUI)에 노출되는 런타임 설정.
// public bool 필드를 추가하면 설정창에서 토글로 다룰 수 있다.
[Serializable]
public class GameSettingData
{
    // Unity 빌드 창을 항상 맨 위로 띄울지 여부.
    public bool useUnityOnTop;
    // 마우스 커서 표시 여부. false면 커서를 숨긴다(키오스크/전시용).
    public bool showMouseCursor;
    // 보조 모니터 터치 위치 보정 (Unity 2022.3.60 이하 Windows 버그 우회, WindowsTouchInput). 끄면 Unity 터치를 그대로 쓴다.
    public bool useWindowsTouchFix = true;
    // 85형 관전 화면: 달리는 동안 PLAYER 01/02 의 실시간 종합 순위(발전량 아래 "현재 3위 / 24명", 아래 발전왕 표에 PLAYER 줄)를 보여 줄지
    public bool showSpectatorLiveRank = true;
}

// 쳇바퀴 1대의 장치·화면 연결.
[Serializable]
public class WheelConfig
{
    // 쳇바퀴 번호 (1, 2). 랭킹 파일과 화면 표시에 쓴다.
    public int wheelId = 1;
    // 회전 센서 컨트롤러 id (port.json 의 controllerId)
    public int controllerId = 1;
    // 32형 터치모니터 디스플레이 번호 (0 = Display 1, -1 = 사용 안함). 사용 안함(모니터 고장 등)이면
    // 그 쳇바퀴 화면·카메라를 끄고 체험을 시작하거나 합류할 수 없게 한다. 혼자 달리는 회차의 1위 고스트 레인으로만 쓰인다.
    public int displayIndex;

    public bool Enabled => displayIndex >= 0;
    // 장치 없이 시험할 때 누르고 있으면 달리는 키 (KeyCode 이름)
    public string simulateKey = "UpArrow";
    // 장치 없이 시험: 누를 때마다 손잡이 잡음/놓음(HOLD/FREE 신호)을 바꾸는 키 (KeyCode 이름). 놓음이면 발전량이 늘지 않는다.
    // 비어 있으면(이 항목이 없던 예전 Setting.json) 쳇바퀴 1 = DownArrow, 2 = S. "None" 이면 끔.
    public string simulateGripKey = "";

    public string GripKeyName => !string.IsNullOrEmpty(simulateGripKey) ? simulateGripKey : wheelId == 1 ? "DownArrow" : wheelId == 2 ? "S" : "None";
}

// 송전전압 1종의 계수. 실제 값이 아니라 체험용 가상 계수.
[Serializable]
public class VoltageOption
{
    public string id = "high";
    // 화면 표시 이름
    public string label = "높은 전압";
    // 송전 중 손실 비율 (0~1). 도착 전력 = 출발 전력 × (1 - lossRate)
    public float lossRate = 0.05f;
    // 승압·강압 설비 비용(원). 판매금액에서 뺀다. 적게 보내면 고전압이 오히려 불리해지도록 둔다.
    // 높은 전압 기본값: 평균 체험자(10km/h)가 끝까지 달렸을 때 높은 전압 판매금액(114원)의 약 30%.
    // wattPerKmh·wonPerKWh 를 바꾸면 이 기준으로 다시 계산해 넣는다.
    public float facilityCostWon;
}

// 프로젝트별로 실행 중에 바뀌는 데이터를 담는 곳 (Setting.json).
// 달려라! 전력 챌린지 운영값. 숫자는 모두 임시값이며 현장·한전 의견에 맞춰 바꾼다.
[Serializable]
public class GameDynamicData
{
    // 발전 체험 시간(초)
    public float runSeconds = 50f;
    // 시작 카운트다운(초)
    public int countdownSeconds = 3;
    // 한 명이 시작한 뒤 다른 쳇바퀴가 같은 회차로 합류할 수 있는 시간(초). 참가 대기 화면에 남은 초가 나온다.
    public float joinWaitSeconds = 15f;
    // 참가가 마감된 뒤 "준비하세요!" 화면(초). 끝나면 카운트다운으로 넘어간다.
    // 0 이면 이 화면 없이 바로 카운트다운으로 넘어간다 (기본). 참가 대기 초를 센 뒤 또 초를 세면 어색해서 뺐다.
    public float readySeconds = 0f;

    // 쳇바퀴 1회전 이동거리(m) = 둘레. (직경 2m → 6.283)
    public float wheelCircumferenceM = 6.283f;
    // 쳇바퀴 1회전에 컨트롤러가 보내는 회전 신호(R1) 수. 센서가 안쪽 기어에 붙어 있어 기어비만큼 신호가 온다.
    // 현장 기어비: 쳇바퀴 1바퀴 = 기어 20바퀴 → 20. 신호 1개 = wheelCircumferenceM / pulsesPerRotation (m).
    public float pulsesPerRotation = 20f;
    // 속도 계산 구간(초). 최근 이 시간 동안 들어온 신호 수로 속도를 낸다. 길수록 숫자가 덜 흔들리고 반응은 늦다.
    public float speedWindowSeconds = 1f;
    // 이 시간(초) 동안 회전 신호가 없으면 멈춘 것으로 본다.
    public float rotationStopSeconds = 5f;
    // 속도 표시 평활 시간(초)
    public float speedSmoothingSeconds = 0.3f;
    // 속도 계산 구간의 신호가 이 속도(km/h)보다 빠르게 환산되면 넘치는 신호를 센서 튐(잡음)으로 보고 무시
    public float maxValidSpeedKmh = 40f;
    // 정지 후 첫 회전 신호는 속도를 아직 모르므로, 화면 캐릭터가 그 신호 1개 거리를 이 시간(초)에 걸쳐 걸어간다
    public float firstRotationSeconds = 2f;

    // 속도 배율. 쳇바퀴가 무거워 평소 달리기보다 속도가 낮게 나오므로, 실제 속도에 이 배율을 곱해 게임 속도로 쓴다.
    // 화면 속도·거리·발전량이 모두 같은 배율로 커진다 (2 면 실제 6km/h → 12km/h). 센서 튐 판정(maxValidSpeedKmh)은 실제 속도 기준.
    public float speedMultiplier = 1f;

    // 회전 신호(R1) 1개당 실제 이동거리(m)
    public float DistancePerPulseM => Mathf.Max(0.01f, wheelCircumferenceM) / Mathf.Max(1f, pulsesPerRotation);
    public float SpeedMultiplier => Mathf.Max(0.1f, speedMultiplier);
    // 회전 신호 1개당 게임 이동거리(m) = 실제 거리 × 속도 배율
    public float GameDistancePerPulseM => DistancePerPulseM * SpeedMultiplier;

    // 환산 발전출력(W) = min(MaxWatt, 속도(km/h) × wattPerKmh). 발전량(Wh)은 거리로만 계산 = 거리(m) × wattPerKmh / 1000 (PowerModel.EnergyFromDistance)
    // 현장 기본 1: 12km/h 로 달리면 12W. 20 이면 걷기 5km/h 100W, 구성안 예시 150W = 7.5km/h (직경 2m 쳇바퀴 1km/h ≈ 2.65rpm)
    public float wattPerKmh = 1f;
    // 최대 출력(W)은 따로 정하지 않고 wattPerKmh × speedometerMaxKmh 로 계산한다.
    // wattPerKmh 를 바꿔도 속도계 끝 속도에서 출력이 최대가 되어 게이지·속도계가 어긋나지 않는다.
    public float MaxWatt => Mathf.Max(0f, wattPerKmh) * Mathf.Max(0f, speedometerMaxKmh);

    // 판매 환산: "이 속도로 saleScaleMinutes 분 달렸을 때" 의 발전량으로 계산 (시안: 100시간)
    public float saleScaleMinutes = 6000f;
    // 판매단가(원/kWh). 도착 전력(kWh) × 이 값이 판매 금액이다.
    // 발전사업자가 한전에 전기를 팔 때 받는 계통한계가격(SMP, 육지)이 최근 kWh 당 약 110~130원이라 그 가운데 값으로 둔다. 한전 자문 후 조정.
    public float wonPerKWh = 120f;
    public List<VoltageOption> voltages = new List<VoltageOption>
    {
        new VoltageOption { id = "low", label = "낮은 전압", lossRate = 0.30f, facilityCostWon = 0f },
        new VoltageOption { id = "high", label = "높은 전압", lossRate = 0.05f, facilityCostWon = 34f },
    };

    // 최종 전력 판매 금액 화면(초). 끝나면 랭킹 화면으로 넘어간다.
    public float saleSeconds = 10f;
    // 판매 금액 화면에서 카드가 하나씩 나타나는 간격(초)
    public float saleStepSeconds = 0.6f;
    // 판매 금액이 0 부터 얻은 금액까지 올라가는 시간(초). 0이면 바로 표시
    public float saleSlotSeconds = 1.8f;

    // 송전 전압 선택 화면에서 무입력 시 대기화면 복귀(초). 0 이하이면 사용 안 함. (그 밖의 화면은 자동으로 넘어간다)
    public float idleTimeoutSeconds = 30f;
    // 랭킹 화면 자동 넘김(초)
    public float resultAutoCloseSeconds = 15f;

    // 속도계 바늘이 끝까지 가는 속도(km/h)이자 출력이 최대(MaxWatt)가 되는 속도. 이보다 빨리 달려도 출력은 늘지 않는다.
    public float speedometerMaxKmh = 30f;
    // 결승선이 체험 끝나기 몇 초 전부터 다가오는지
    public float finishApproachSeconds = 10f;
    // 3D 배경(기둥·레일)이 달린 1m 마다 흘러가는 거리(유닛). 클수록 같은 속도에서 배경이 빨리 지나간다.
    public float raceScrollPerMeter = 1.5f;
    // (예전 raceGapPerMeter 는 없앴다: 32형·85형 모두 실제 거리 차 = raceScrollPerMeter 비율로 벌어진다)
    // 32형·85형: 상대·1위 기록이 실제 거리 차만큼 앞에 보이는 최대 거리(m). 이보다 더 앞서면 이 거리에 머문다 (너무 멀어 점처럼 보이는 것 방지).
    // 85형은 약 55m 부터 앞 바퀴가 화면 위로 완전히 나가며, 그때는 화면 맨 위 화살표와 "몇 m 앞서는 중" 표시가 대신 보여 준다.
    public float raceScreenMaxAheadM = 100f;
    // 85형 2인 경주: 거리 차가 이 값(m) 이상 벌어지면 화면을 앞선 사람 시점으로 바로 바꾼다 (앞 바퀴가 제자리, 뒤처진 바퀴는 아래로 빠짐).
    // 거리 차가 spectatorReturnGapM 밑으로 다시 좁혀지면 뒤처진 사람 시점으로 돌아온다. 85형은 원근이 커서 약 10m 앞이면 앞 바퀴가 화면 위쪽 발전량 글자 뒤로 작아지고 약 55m 면 화면 위로 나간다
    // (그 사이는 화면 맨 위 "앞서는 중" 표시가 보여 줌). 기본 20m (현장 확인값). 0 이면 끔.
    public float spectatorFollowGapM = 20f;
    // 85형 2인 경주: 앞선 사람 시점에서 거리 차가 이 값(m) 밑으로 좁혀지면 뒤처진 사람 시점으로 돌아온다.
    // spectatorFollowGapM 보다 작아야 그 근처에서 화면이 왔다 갔다 하지 않는다 (크거나 같으면 spectatorFollowGapM - 1m 로 쓴다). 기본 10m.
    public float spectatorReturnGapM = 10f;
    // 85형 2인 경주: 한 사람이 이 시간(초) 동안 멈춰 있으면 중도포기로 보고 계속 달리는 사람 시점으로 바꾼다
    // (뒤처진 사람이 포기하면 앞선 사람, 앞선 사람이 포기하면 뒤처진 사람). 0 이면 끔.
    public float spectatorQuitSeconds = 3f;
    // 캐릭터 달리기 동작 배속. 막 움직이기 시작할 때 characterAnimMinSpeed(걷듯이 느리게)에서
    // characterAnimMaxKmh 에서 characterAnimMaxSpeed 까지 속도에 비례해 빨라진다.
    // 초등 고학년~중학생이 2m 쳇바퀴에서 내는 속도(예상: 걷기 3~4, 조깅 6~8, 열심히 10~13, 순간 최고 15~18km/h)에 맞춘 값:
    // 4km/h 0.7배, 7km/h 1배, 12km/h 1.4배, 18km/h 이상 2배
    public float characterAnimMinSpeed = 0.5f;
    public float characterAnimMaxSpeed = 2f;
    public float characterAnimMaxKmh = 18f;
    // 85형 아래 칸(랭킹 → 왜 그럴까요? → 우리와 어떤 관련이?)이 바뀌는 간격(초)
    public float spectatorInfoSeconds = 10f;
    // 85형 관전 화면: 달리기가 끝난 뒤 승자(1인 체험은 도전 결과) 발표를 보여 주는 시간(초)
    public float spectatorWinnerSeconds = 6f;
    // 85형 관전 화면: 참가자가 모두 랭킹 화면에 가면 종합 순위 발표를 띄운다. 회차가 먼저 끝나도 최소 이 시간(초)은 보여 준다.
    public float spectatorRankingSeconds = 10f;

    // 소리 (0~1). 소리 파일과 이름은 StreamingAssets/Audio/sound.json
    public float masterVolume = 1f;
    public float bgmVolume = 0.5f;
    public float sfxVolume = 1f;
    // 음소거. 볼륨 값은 그대로 두므로 풀면 원래 크기로 돌아온다.
    public bool bgmMuted = false;
    public bool sfxMuted = false;
    // BGM 이 바뀔 때 앞 곡이 줄어들고 다음 곡이 커지는 시간(초)
    public float bgmFadeSeconds = 1f;

    // 쳇바퀴별 연결 (PC 1대에 쳇바퀴 2대)
    public List<WheelConfig> wheels = new List<WheelConfig>
    {
        new WheelConfig { wheelId = 1, controllerId = 1, displayIndex = 0, simulateKey = "UpArrow", simulateGripKey = "DownArrow" },
        new WheelConfig { wheelId = 2, controllerId = 2, displayIndex = 1, simulateKey = "W", simulateGripKey = "S" },
    };
    // 85형 관전 화면 디스플레이 번호 (-1 = 사용 안함)
    public int spectatorDisplayIndex = 2;

    // wheelId 쳇바퀴 설정 (없으면 null)
    public WheelConfig Wheel(int wheelId)
    {
        if (wheels == null) return null;
        foreach (var w in wheels)
            if (w != null && w.wheelId == wheelId) return w;
        return null;
    }
    // 설정창·RS232 디버그 패널·F1 도움말을 띄울 디스플레이 번호 (0 = Display 1). 관람객 32형 화면을 가리지 않게 85형 쪽(2 = Display 3).
    public int operatorDisplayIndex = 2;
}

[Serializable]
public class PortConfig
{
    public int controllerId;
    public string com;
    public int baudLate;
    // RS232 사용 여부. false면 해당 컨트롤러는 포트를 열지 않는다.
    public bool enabled = true;
}

[Serializable]
public class PortJson
{
    // 컨트롤러별 전용 포트 목록. 필요한 만큼 port.json 에서 늘려 쓴다.
    public List<PortConfig> ports = new List<PortConfig>
    {
        new PortConfig { controllerId = 1, com = "COM1", baudLate = 19200, enabled = false },
    };
}

[Serializable]
public class TcpJson
{
    // 메인 서버 접속 주소와 포트
    public string host = "127.0.0.1";
    public int port = 5000;
    // 끊겼을 때 재시도 간격(초). 0 이하이면 재연결 시도하지 않음.
    public float reconnectIntervalSeconds = 3f;
    // 송신 메시지 끝에 줄바꿈을 자동으로 붙일지 여부
    public bool appendOutgoingLineEnding = true;
}

public class JsonManager : MonoBehaviour
{
    public static JsonManager instance;
    public GameSettingData gameSettingData = new GameSettingData();
    public PortJson portJson = new PortJson();
    public TcpJson tcpJson = new TcpJson();
    public GameDynamicData gameDynamicData = new GameDynamicData();

    private string gameDataPath;
    private string gameDynamicDataPath;
    private string portPath;
    private string tcpPath;

    public string GameDataPath => gameDataPath;
    // 설정 파일이 모여 있는 폴더 (설정창에 표시용)
    public static string ConfigFolder => Application.persistentDataPath;

    // 싱글톤을 초기화하고 JSON 파일에서 런타임 설정 데이터를 불러옵니다.
    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else if (instance != this)
        {
            Destroy(gameObject);
            return;
        }

        // 설정 파일은 모두 persistentDataPath 에 둔다 (빌드를 덮어써도 현장 값 유지).
        // StreamingAssets 의 같은 이름 파일은 첫 실행 때 복사해 오는 기본값 원본이다.
        portPath = Path.Combine(ConfigFolder, "port.json");
        tcpPath = Path.Combine(ConfigFolder, "tcp.json");
        gameDynamicDataPath = Path.Combine(ConfigFolder, "Setting.json");
        gameDataPath = Path.Combine(ConfigFolder, "gameSettingData.json");

        gameSettingData ??= new GameSettingData();
        gameDynamicData ??= new GameDynamicData();
        portJson ??= new PortJson();
        tcpJson ??= new TcpJson();

        gameSettingData = LoadConfig(gameDataPath, gameSettingData);
        gameDynamicData = LoadConfig(gameDynamicDataPath, gameDynamicData);
        portJson = LoadConfig(portPath, portJson);
        tcpJson = LoadConfig(tcpPath, tcpJson);
        Debug.Log($"설정 폴더: {ConfigFolder}");
    }

    // persistentDataPath 설정 파일을 읽는다.
    // 없으면 StreamingAssets 의 같은 이름 파일을 복사해 오고, 그것도 없으면 코드 기본값으로 만든다.
    // 읽은 뒤 다시 저장해서 새로 추가된 필드도 파일에 기본값으로 채운다.
    // 읽기에 실패하면 기본값으로 실행한다 (파일은 덮어쓰지 않음).
    public static T LoadConfig<T>(string path, T data) where T : new()
    {
        if (data == null) data = new T();

        try
        {
            if (!File.Exists(path))
            {
                string source = Path.Combine(Application.streamingAssetsPath, Path.GetFileName(path));
                if (File.Exists(source))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.Copy(source, path);
                    Debug.Log($"기본 설정 복사: {source} -> {path}");
                }
            }

            data = LoadData(path, data);
        }
        catch (Exception ex)
        {
            Debug.LogError($"설정 파일 읽기 실패 - 기본값으로 실행: {path}\n{ex.Message}");
            return data;
        }

        try { SaveData(data, path); }
        catch (Exception ex) { Debug.LogError($"설정 파일 저장 실패: {path}\n{ex.Message}"); }
        return data;
    }

    // 현재 운영값(Setting.json)을 저장한다. 설정창에서 숫자 값을 바꿨을 때 호출.
    public void SaveGameDynamicData()
    {
        SaveData(gameDynamicData, gameDynamicDataPath);
    }

    // 포트 설정(port.json)을 저장한다. 디버그 패널에서 COM 포트를 바꿨을 때 호출.
    public void SavePortJson()
    {
        SaveData(portJson, portPath);
    }

    // 현재 게임 설정 데이터를 gameSettingData.json 파일에 저장합니다.
    public void SaveGameSettingData()
    {
        SaveData(gameSettingData, gameDataPath);
    }

    // 지정한 경로에 JSON 파일을 생성하거나 덮어씁니다.
    public static void SaveData<T>(T jsonObject, string path) where T : new()
    {
        if (jsonObject == null)
            jsonObject = new T();

        string directoryPath = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directoryPath) && !Directory.Exists(directoryPath))
            Directory.CreateDirectory(directoryPath);

        string json = JsonUtility.ToJson(jsonObject, true);
        File.WriteAllText(path, json);
        Debug.Log($"Saved JSON: {path}");
    }

    // JSON 파일을 읽고, 파일이 없으면 기본값으로 새 파일을 만듭니다.
    // FromJsonOverwrite를 사용해 json에 없는 필드는 인스턴스 기본값을 유지한다.
    // (예: 기존 port.json에 enabled 필드가 없어도 PortConfig.enabled = true 가 보존됨)
    public static T LoadData<T>(string path, T data) where T : new()
    {
        if (data == null) data = new T();

        if (!File.Exists(path))
        {
            Debug.LogWarning($"JSON file does not exist. Creating a new file: {path}");
            SaveData(data, path);
            return data;
        }

        Debug.Log($"Loaded JSON: {path}");
        string json = File.ReadAllText(path);
        JsonUtility.FromJsonOverwrite(json, data);
        return data;
    }
}
