using System;
using System.Collections.Generic;

// 소음 종류 하나의 값 (Noise_Sheet 한 줄 — 이름 | 종류 | 사거리 | 세기, 이름은 시트 표시용이라 저장 안 함)
[Serializable]
public class FNoiseData
{
    public string Type;      // 종류 (ENoiseType 이름, B열)
    public float  Radius;    // 사거리 (m, C열)
    public float  Intensity; // 세기 (D열)
}

// 소음 파일(NoiseData.json)의 종류 목록 — JsonUtility는 목록만 바로 저장하지 못해 한 번 감쌈
[Serializable]
public class NoiseDataList
{
    public List<FNoiseData> Noises = new List<FNoiseData>();
}
