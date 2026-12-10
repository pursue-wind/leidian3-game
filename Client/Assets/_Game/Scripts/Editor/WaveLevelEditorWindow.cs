#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Leidian.Editor
{
    [Serializable]
    public sealed class WaveSpawnSpec
    {
        public float triggerTimeSec = 1.0f;
        public string enemyTier = "Minion";
        public int count = 5;
        public Vector2 bezierP0 = new Vector2(-4f, 9f);
        public Vector2 bezierP1 = new Vector2(0f, 3f);
        public Vector2 bezierP2 = new Vector2(4f, -2f);
        public string bulletPattern = "Fan3";
    }

    [Serializable]
    public sealed class StageWaveDocument
    {
        public int stageId = 1;
        public string bossId = "boss_01_vanguard";
        public List<WaveSpawnSpec> waves = new List<WaveSpawnSpec>();
    }

    /// <summary>
    /// Designer-friendly Wave & Bezier Path Level Editor (F3.5).
    /// Menu: Leidian -> Wave & Level Editor
    /// </summary>
    public sealed class WaveLevelEditorWindow : EditorWindow
    {
        private StageWaveDocument _doc = new StageWaveDocument();
        private Vector2 _scroll;

        [MenuItem("Leidian/Wave & Level Editor")]
        public static void Open()
        {
            GetWindow<WaveLevelEditorWindow>("Leidian Wave Editor");
        }

        private void OnGUI()
        {
            GUILayout.Label("代号·雷电 波次与路径编辑器 (F3.5)", EditorStyles.boldLabel);
            _doc.stageId = EditorGUILayout.IntSlider("Stage ID", _doc.stageId, 1, 100);
            _doc.bossId = EditorGUILayout.TextField("Boss ID", _doc.bossId);

            if (GUILayout.Button("+ 添加波次"))
            {
                _doc.waves.Add(new WaveSpawnSpec { triggerTimeSec = _doc.waves.Count * 6.0f + 1.0f });
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            for (int i = 0; i < _doc.waves.Count; i++)
            {
                WaveSpawnSpec w = _doc.waves[i];
                EditorGUILayout.BeginVertical("box");
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label("Wave #" + (i + 1), EditorStyles.boldLabel);
                if (GUILayout.Button("删除", GUILayout.Width(50)))
                {
                    _doc.waves.RemoveAt(i);
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    break;
                }
                EditorGUILayout.EndHorizontal();

                w.triggerTimeSec = EditorGUILayout.FloatField("Trigger Sec", w.triggerTimeSec);
                w.enemyTier = EditorGUILayout.TextField("Tier (Minion/Elite/EliteCaptain)", w.enemyTier);
                w.count = EditorGUILayout.IntSlider("Count", w.count, 1, 24);
                w.bezierP0 = EditorGUILayout.Vector2Field("Path P0", w.bezierP0);
                w.bezierP1 = EditorGUILayout.Vector2Field("Path Control P1", w.bezierP1);
                w.bezierP2 = EditorGUILayout.Vector2Field("Path P2", w.bezierP2);
                w.bulletPattern = EditorGUILayout.TextField("Bullet Pattern", w.bulletPattern);
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndScrollView();

            if (GUILayout.Button("导出关卡波次 JSON"))
            {
                string dir = Path.Combine(Application.dataPath, "_Game/Resources/Config/Waves");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "stage_" + _doc.stageId + ".json");
                File.WriteAllText(file, JsonUtility.ToJson(_doc, true));
                AssetDatabase.Refresh();
                Debug.Log("[WaveLevelEditor] Exported " + file);
            }
        }
    }
}
#endif
