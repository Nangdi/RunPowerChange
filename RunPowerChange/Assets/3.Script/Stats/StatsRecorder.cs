using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

// 관람 통계 월별 CSV (공통). persistentDataPath/Stats/YYYY-MM_<kind>.csv
//  - kind 예: "sessions"(체험 1회당 1줄). 요약 파일만 쓴다 (동작 1건당 1줄인 events 파일은 만들지 않음, 횟수는 요약 줄의 열로)
//  - 각 파일·열의 뜻은 프로젝트가 WriteText 로 README.txt 를 써서 남긴다 (앱을 켤 때마다 덮어씀)
//  - 파일은 한 달 단위로 나뉜다 (쓰는 순간의 달). 엑셀에서 한글이 깨지지 않게 UTF-8 BOM, 첫 줄은 헤더.
//  - 체험형은 체험 1회가 끝날 때 그 체험의 줄들을 AppendRows로 한꺼번에 쓴다 (체험 중에는 파일을 열지 않음).
//  - 쓰기·읽기에 실패해도 앱은 멈추지 않고 로그만 남긴다 (같은 오류는 한 번만).
//    엑셀로 파일을 열어 두면 잠겨서 그동안의 기록은 빠질 수 있다.
public static class StatsRecorder
{
    public static string Folder => Path.Combine(Application.persistentDataPath, "Stats");

    private static readonly HashSet<string> warned = new HashSet<string>();

    // Stats 폴더에 텍스트 파일(README 등)을 통째로 쓴다 (UTF-8 BOM, 덮어씀).
    public static void WriteText(string fileName, string text)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, fileName), text, new UTF8Encoding(true));
        }
        catch (Exception ex)
        {
            WarnOnce($"[Stats] 기록 실패 ({fileName}): {ex.Message}");
        }
    }

    public static string FilePath(string kind, DateTime month) => Path.Combine(Folder, $"{month:yyyy-MM}_{kind}.csv");

    public static void Append(string kind, IList<string> header, IList<string> values) =>
        AppendRows(kind, header, new List<IList<string>> { values });

    // 이번 달 파일에 여러 줄을 한 번에 덧붙인다. 파일이 없으면 헤더부터 쓴다.
    public static void AppendRows(string kind, IList<string> header, IList<IList<string>> rows)
    {
        if (rows == null || rows.Count == 0) return;
        string path = FilePath(kind, DateTime.Now);
        try
        {
            Directory.CreateDirectory(Folder);
            bool isNew = !File.Exists(path) || new FileInfo(path).Length == 0;
            // 새 파일(위치 0)일 때만 BOM이 들어간다
            using (var writer = new StreamWriter(path, true, new UTF8Encoding(true)))
            {
                if (isNew) writer.WriteLine(Join(header));
                foreach (var values in rows) writer.WriteLine(Join(values));
            }
        }
        catch (Exception ex)
        {
            WarnOnce($"[Stats] 기록 실패 ({Path.GetFileName(path)}): {ex.Message}");
        }
    }

    // from~to 날짜가 걸친 달의 파일을 모두 읽어 헤더 이름 → 값 사전 목록으로 돌려준다 (날짜 거르기는 호출하는 쪽에서).
    public static List<Dictionary<string, string>> Read(string kind, DateTime from, DateTime to)
    {
        var rows = new List<Dictionary<string, string>>();
        var month = new DateTime(from.Year, from.Month, 1);
        var last = new DateTime(to.Year, to.Month, 1);
        for (; month <= last; month = month.AddMonths(1))
        {
            string path = FilePath(kind, month);
            if (!File.Exists(path)) continue;
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    List<string> header = null;
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        if (line.Length == 0) continue;
                        List<string> cells = Split(line);
                        if (header == null) { header = cells; continue; }
                        var row = new Dictionary<string, string>();
                        for (int i = 0; i < header.Count && i < cells.Count; i++) row[header[i]] = cells[i];
                        rows.Add(row);
                    }
                }
            }
            catch (Exception ex)
            {
                WarnOnce($"[Stats] 읽기 실패 ({Path.GetFileName(path)}): {ex.Message}");
            }
        }
        return rows;
    }

    private static string Join(IList<string> values)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < values.Count; i++)
        {
            if (i > 0) sb.Append(',');
            string v = values[i] ?? "";
            if (v.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0) sb.Append('"').Append(v.Replace("\"", "\"\"")).Append('"');
            else sb.Append(v);
        }
        return sb.ToString();
    }

    private static List<string> Split(string line)
    {
        var cells = new List<string>();
        var sb = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else sb.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { cells.Add(sb.ToString()); sb.Length = 0; }
            else sb.Append(c);
        }
        cells.Add(sb.ToString());
        return cells;
    }

    private static void WarnOnce(string message)
    {
        if (!warned.Add(message)) return;
        Debug.LogWarning(message);
    }
}
