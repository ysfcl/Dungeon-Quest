using UnityEngine;
using System.Collections.Generic;
using System.Collections;

public class TrainingSceneManager_sc : MonoBehaviour
{
    public static TrainingSceneManager_sc Instance; //  STATIC EKLE
    
    public GameObject enemyPrefab;
    private Enemy_sc enemy1, enemy2;
    
    void Awake()
    {
        Instance = this; //  AWake'TE ATAMA
        Debug.Log(" TrainingManager Instance atandı");
    }
    
    void Start()
    {
        Debug.Log(" Training Manager Başladı - Basit Mod");
        
        // Spawn
        GameObject e1 = Instantiate(enemyPrefab, new Vector2(-3, 0), Quaternion.identity);
        GameObject e2 = Instantiate(enemyPrefab, new Vector2(3, 0), Quaternion.identity);
        
        e1.name = "Enemy1";
        e2.name = "Enemy2";
        
        enemy1 = e1.GetComponent<Enemy_sc>();
        enemy2 = e2.GetComponent<Enemy_sc>();
        
        // Opponent atama
        enemy1.opponent = enemy2;
        enemy2.opponent = enemy1;
        
        // Training modu
        enemy1.trainingMode = true;
        enemy2.trainingMode = true;
        
        Debug.Log(" Enemy'ler hazır. Sonsuz dövüş başlıyor...");
    }
    
    // Enemy öldüğünde çağrılacak
    public void OnEnemyDied(Enemy_sc deadEnemy)
    {
        Debug.Log($" OnEnemyDied çağrıldı: {deadEnemy.name}");
        
        if (deadEnemy == null || enemy1 == null || enemy2 == null)
        {
            Debug.LogError(" Enemy null!");
            return;
        }
        
        StartCoroutine(ResetAfterDeath());
    }
    
    IEnumerator ResetAfterDeath()
    {
        Debug.Log("⏱ ResetAfterDeath BAŞLADI");
    yield return new WaitForSeconds(0.8f); // 👈 1.5 yerine 0.8
    
    Debug.Log(" Reset işlemi başlıyor...");
    
    // Brain'leri kaydet
    if (enemy1 != null && enemy1.brain != null)
        enemy1.brain.SaveModelToFile();
    
    if (enemy2 != null && enemy2.brain != null)
        enemy2.brain.SaveModelToFile();
    
    // Reset yap
    if (enemy1 != null)
    {
        enemy1.FullReset();
        enemy1.transform.position = new Vector2(-3, 0);
    }
    
    if (enemy2 != null)
    {
        enemy2.FullReset();
        enemy2.transform.position = new Vector2(3, 0);
    }
    
    Debug.Log(" RESET TAMAMLANDI - Yeni round başlıyor!");
    }
}
