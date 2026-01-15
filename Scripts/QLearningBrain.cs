using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class QLearningBrain : MonoBehaviour
{
    [Header("General Settings")]
    public float learningRate = 0.5f;
    public float discount = 0.95f;
    public float exploration = 0.3f;

    [Header("File Settings")]
    public string saveFileName = "RLBrain.json";

    public Enemy_sc enemy;
    public bool modelLoaded = false;
    public List<float> lastInputs;
    public int lastAction = -1;
    public bool pendingSave = false;

    private float saveTimer;
    private float saveInterval = 5f; // 3 → 5 saniye (daha seyrek kaydet)
    private List<float> currentInputs = new();
    private List<ActionDefinition> actions = new();
    private Dictionary<string, float[]> Q = new();
    private string savePath;

    [Serializable]
    public class ActionDefinition
    {
        public string actionName;
        public Action<object[]> method;
        public int parameterCount;

        public ActionDefinition(string name, Action<object[]> func, int paramCount)
        {
            actionName = name;
            method = func;
            parameterCount = paramCount;
        }
    }

    [Serializable]
    private class SaveModel
    {
        public int inputCount;
        public int actionCount;
        public List<string> stateKeys = new();
        public List<QRowWrapper> qValues = new();
    }

    [Serializable]
    public class QRowWrapper
    {
        public float[] values;
    }

    void Awake()
    {
        enemy = GetComponent<Enemy_sc>();

        RegisterAction("Idle", p => enemy.horizontalInput = 0, 0);
        RegisterAction("MoveLeft", p => enemy.horizontalInput = -1, 0);
        RegisterAction("MoveRight", p => enemy.horizontalInput = +1, 0);
        RegisterAction("Jump", p => enemy.Jump(), 0);
        RegisterAction("Attack", p => enemy.Attack(), 0);

        #if UNITY_WEBGL && !UNITY_EDITOR
            savePath = Path.Combine(Application.persistentDataPath, saveFileName);
        #else
            savePath = Path.Combine(Application.dataPath, saveFileName);
        #endif

        Debug.Log($" Q-Learning save path: {savePath}");

        if (File.Exists(savePath))
        {
            Debug.Log(" Var olan model yükleniyor...");
            LoadOrCreateModel();
        }
        else
        {
            Debug.Log(" Model bulunamadı, yeni oluşturuluyor...");
            CreateNewModel();
        }

        // TRAINING MODE: Agresif öğrenme
        if (enemy.trainingMode)
        {
            exploration = 0.6f;  // %60 rastgele (YÜKSEK KEŞİF)
            learningRate = 0.5f; // HIZLI ÖĞRENME
        }
    }

    void Update()
    {
        if (enemy == null || !enemy.trainingMode) return;

        saveTimer += Time.deltaTime;
        
        // DÜZENLEME: Her 3 saniyede kaydet
        if (saveTimer >= saveInterval && Q.Count > 0)
        {
            SaveModelToFile();
            saveTimer = 0f;
            pendingSave = false;
        }
    }

    public void SetInputs(List<float> inputs)
    {
        currentInputs = inputs;
    }

    public void RegisterAction(string name, Action<object[]> method, int parameterCount)
    {
        actions.Add(new ActionDefinition(name, method, parameterCount));
    }

    public int DecideAction()
    {
        if (currentInputs == null || actions.Count == 0)
        {
            Debug.LogWarning("Input veya action yok!");
            return 0;
        }

        string state = EncodeState(currentInputs);
        EnsureStateExists(state);

        // Exploration (rastgele)
        if (UnityEngine.Random.value < exploration)
        {
            lastInputs = new List<float>(currentInputs);
            lastAction = UnityEngine.Random.Range(0, actions.Count);
            return lastAction;
        }

        // Exploitation (en iyi Q değeri)
        float[] qRow = Q[state];
        int bestIndex = 0;
        float bestVal = qRow[0];

        for (int i = 1; i < qRow.Length; i++)
        {
            if (qRow[i] > bestVal)
            {
                bestVal = qRow[i];
                bestIndex = i;
            }
        }

        lastInputs = new List<float>(currentInputs);
        lastAction = bestIndex;
        return bestIndex;
    }

    public void ExecuteAction(int actionIndex, params object[] parameters)
    {
        if (actionIndex < 0 || actionIndex >= actions.Count)
        {
            Debug.LogError($"Geçersiz action index: {actionIndex}");
            return;
        }

        actions[actionIndex].method.Invoke(parameters);
    }

    public void Reward(float value)
    {
        if (lastInputs == null || lastAction < 0) return;
        
        string oldState = EncodeState(lastInputs);
        string newState = EncodeState(enemy.CollectInputs());
        
        ApplyReward(value, oldState, newState);
    }

    public void Punish(float value)
    {
        if (lastInputs == null || lastAction < 0) return;
        
        string oldState = EncodeState(lastInputs);
        string newState = EncodeState(enemy.CollectInputs());
        
        ApplyReward(-Mathf.Abs(value), oldState, newState);
    }

    private void ApplyReward(float reward, string oldState, string newState)
    {
        if (lastAction < 0 || lastInputs == null) return;
        
        EnsureStateExists(oldState);
        EnsureStateExists(newState);
        
        int action = lastAction;
        float[] qRow = Q[oldState];
        float maxNext = Max(Q[newState]);
        float oldQ = qRow[action];
        
        // Q-Learning formülü
        float newQ = oldQ + learningRate * (reward + (discount * maxNext) - oldQ);
        
        // Q-değerini sınırla (-10 ile +10 arası, geniş aralık)
        qRow[action] = Mathf.Clamp(newQ, -10f, 10f);
        
        pendingSave = true;
    }

    private float Max(float[] arr)
    {
        if (arr == null || arr.Length == 0) return 0;
        
        float m = arr[0];
        for (int i = 1; i < arr.Length; i++)
            if (arr[i] > m) m = arr[i];
        return m;
    }

    private void EnsureStateExists(string state)
    {
        if (!Q.ContainsKey(state))
        {
            Q[state] = new float[actions.Count];
            pendingSave = true;
        }
    }

    // DÜZENLEME: Basitleştirilmiş state encoding (2 seviye: 0/1)
    private string EncodeState(List<float> inputs)
    {
        if (inputs == null || inputs.Count == 0)
            return "0_0_0_0_0";
        
        // Her değeri 0 veya 1 yap (2^5 = 32 olası state)
        string[] simple = new string[inputs.Count];
        for (int i = 0; i < inputs.Count; i++)
        {
            simple[i] = inputs[i] < 0.5f ? "0" : "1";
        }
        
        return string.Join("_", simple);
    }

    private void LoadOrCreateModel()
    {
        if (!File.Exists(savePath))
        {
            Debug.LogWarning(" Model dosyası bulunamadı, yeni oluşturuluyor...");
            CreateNewModel();
            return;
        }

        try
        {
            string json = File.ReadAllText(savePath);
            
            if (string.IsNullOrEmpty(json))
            {
                Debug.LogWarning(" Dosya boş, yeni oluşturuluyor...");
                CreateNewModel();
                return;
            }

            SaveModel model = JsonUtility.FromJson<SaveModel>(json);
            
            if (model == null || model.stateKeys == null || model.stateKeys.Count == 0)
            {
                Debug.LogWarning(" JSON bozuk veya boş, yeni oluşturuluyor...");
                CreateNewModel();
                return;
            }

            Q = new Dictionary<string, float[]>();
            for (int i = 0; i < model.stateKeys.Count; i++)
                Q[model.stateKeys[i]] = model.qValues[i].values;

            Debug.Log($" Model yüklendi! Toplam state: {Q.Count}, Dosya: {savePath}");
            modelLoaded = true;
        }
        catch (Exception e)
        {
            Debug.LogError($" Model yüklenemedi: {e.Message}");
            
            // Hatalı dosyayı yedekle
            try
            {
                string corruptPath = savePath + ".corrupt";
                File.Copy(savePath, corruptPath, true);
                Debug.Log($" Bozuk dosya yedeklendi: {corruptPath}");
            }
            catch { }
            
            CreateNewModel();
        }
    }

    private void CreateNewModel()
    {
        Q = new Dictionary<string, float[]>();
        // BOŞ KAYIT YAPMA! Sadece dictionary oluştur
        Debug.Log(" Yeni boş model oluşturuldu (henüz kaydedilmedi).");
    }

    public void Save() => SaveModelToFile();

    public void SaveModelToFile()
    {
        // BOŞ MODEL KAYDETME!
        if (Q.Count == 0)
        {
            Debug.LogWarning(" Q-Table boş, kayıt atlandı!");
            return;
        }
        
        try
        {
            SaveModel model = new SaveModel();
            model.inputCount = 5;
            model.actionCount = actions.Count;
            
            foreach (var kvp in Q)
            {
                model.stateKeys.Add(kvp.Key);
                model.qValues.Add(new QRowWrapper { values = kvp.Value });
            }
            
            string json = JsonUtility.ToJson(model, true);
            
            #if UNITY_WEBGL
                string path = Path.Combine(Application.persistentDataPath, saveFileName);
            #else
                string path = Path.Combine(Application.dataPath, saveFileName);
            #endif
            
            // BACKUP OLUŞTUR (önceki dosya varsa)
            if (File.Exists(path))
            {
                string backupPath = path + ".backup";
                File.Copy(path, backupPath, true);
            }
            
            File.WriteAllText(path, json);
            Debug.Log($" Model kaydedildi! States: {Q.Count}, Dosya: {path}");
            
            pendingSave = false;
        }
        catch (Exception e)
        {
            Debug.LogError($" Kaydetme hatası: {e.Message}");
        }
    }

    public void InitTraining()
    {
        CreateNewModel();
        exploration = 0.6f;  // %60 keşif
        learningRate = 0.5f; // Hızlı öğrenme
        modelLoaded = true;
        Debug.Log("🎓 Training modu başlatıldı!");
    }

    public void LoadModel()
    {
        LoadOrCreateModel();
        exploration = 0.2f; // %20 rastgele (daha akıllı)
        learningRate = 0f;  // Öğrenme kapalı
        modelLoaded = true;
        Debug.Log(" AI modu - Eğitim kapalı!");
    }

    void OnApplicationQuit()
    {
        if (Q.Count > 0)
        {
            SaveModelToFile();
            Debug.Log(" Uygulama kapanırken model kaydedildi.");
        }
    }

    void OnDestroy()
    {
        if (Q.Count > 0 && enemy != null && enemy.trainingMode)
        {
            SaveModelToFile();
            Debug.Log(" Obje destroy edilirken model kaydedildi.");
        }
    }
}
