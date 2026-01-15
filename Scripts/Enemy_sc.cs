using System.Collections;
using Unity.VisualScripting;
using UnityEngine;
using System.Collections.Generic;

public class Enemy_sc : MonoBehaviour
{
    [SerializeField] private float _speed = 5f;
    [SerializeField] private float _attackSuresi = 0.18f;
    private Rigidbody2D _rb;
    [SerializeField] private Collider2D _attackHitbox;
    private Animator _anim;

    [SerializeField] private bool _isAlive = true;
    [SerializeField] private bool _isGrounded = true;
    [SerializeField] private int lives = 3;

    public bool trainingMode = true;
    private Vector2 spawnPosition;
    public float horizontalInput;
    private float episodeTimer;
    public float maxEpisodeTime = 15f; // 30 → 15 saniye (HIZLI ROUND)
    public QLearningBrain brain;
    public Enemy_sc opponent;
    private float tick;
    public float tickRate = 0.1f; // 0.15 → 0.1 (ÇOK HIZLI KARAR)

    private float lastDistanceToOpponent = 999f;
    private float rewardTimer = 0f;
    private float rewardInterval = 0.3f; // 0.5 → 0.3 (ÇOK SIK ÖDÜL)
    
    // AGRESİF ÖDÜL TAKIBI
    private int consecutiveIdleCount = 0;
    private int consecutiveApproachCount = 0;

    void Start()
    {
        _rb = GetComponent<Rigidbody2D>();
        _anim = GetComponent<Animator>();
    
        if (_attackHitbox != null)
            _attackHitbox.enabled = false;
    
        _rb.freezeRotation = true;
        spawnPosition = transform.position;
        brain = GetComponent<QLearningBrain>();

        if (trainingMode)
            gameObject.tag = "Enemy";

        // AI MOD KONTROLÜ
        if (PlayerPrefs.GetInt("UseAI", 0) == 1)
        {
            if (brain != null)
            {
                brain.LoadModel();
                brain.exploration = 0.2f;  // %20 rastgele
                Debug.Log($" {gameObject.name} AI MODUNDA - Model yüklendi");
            }
        }
        else if (!trainingMode)
        {
            // TAMAMEN RASTGELE MOD
            if (brain != null)
            {
                brain.exploration = 1.0f;   // %100 rastgele
                brain.learningRate = 0f;    // Öğrenme yok
                Debug.Log($" {gameObject.name} RASTGELE MODUNDA");
            }
        }
        

        Debug.Log($"{gameObject.name} başladı - Training: {trainingMode}");
    }

    void Update()
    {
        if (!_isAlive) return;

        if (trainingMode)
        {
            if (opponent == null || brain == null || opponent.brain == null)
            {
                Debug.LogError($"{gameObject.name} - OPPONENT veya BRAIN YOK!");
                return;
            }

            // DÜŞME - BÜYÜK CEZA
            if (transform.position.y < -5f)
            {
                _isAlive = false;
                brain.Punish(10f);        // 5 → 10 (BÜYÜK CEZA)
                opponent.brain.Reward(5f); // 3 → 5 (BÜYÜK ÖDÜL)
                
                if (TrainingSceneManager_sc.Instance != null)
                {
                    TrainingSceneManager_sc.Instance.OnEnemyDied(this);
                }
                return;
            }

            // ÖDÜL SİSTEMİ - ÇOK SIK
            rewardTimer += Time.deltaTime;
            if (rewardTimer >= rewardInterval)
            {
                rewardTimer = 0f;
                GiveAggressiveRewards();
            }

            // Input topla ve karar ver
            List<float> inputs = CollectInputs();
            brain.SetInputs(inputs);

            tick += Time.deltaTime;
            if (tick >= tickRate)
            {
                tick = 0;
                int actionIndex = brain.DecideAction();
                
                // IDLE CEZASI
                if (actionIndex == 0)
                {
                    consecutiveIdleCount++;
                    if (consecutiveIdleCount > 3)
                    {
                        brain.Punish(0.2f); // Çok bekleyen ceza yer
                    }
                }
                else
                {
                    consecutiveIdleCount = 0;
                }
                
                brain.ExecuteAction(actionIndex);
            }
        }
        else
        {
            // NORMAL OYUN MODU
            if (brain != null)
            {
                List<float> inputs = CollectInputs();
                brain.SetInputs(inputs);

                tick += Time.deltaTime;
                if (tick >= tickRate)
                {
                    tick = 0;
                    int actionIndex = brain.DecideAction();
                    brain.ExecuteAction(actionIndex);
                }
            }
        }

        // EPİSODE SÜRESİ - ORTA CEZA
        episodeTimer += Time.deltaTime;
        if (episodeTimer >= maxEpisodeTime && trainingMode)
        {
            _isAlive = false;
            brain.Punish(3f);          // 1 → 3 (Süre doldu cezası)
            opponent.brain.Punish(3f); // 1 → 3
            
            if (TrainingSceneManager_sc.Instance != null)
            {
                TrainingSceneManager_sc.Instance.OnEnemyDied(this);
            }
            return;
        }

        // Hareket
        _rb.velocity = new Vector2(horizontalInput * _speed, _rb.velocity.y);
    }

    // AGRESİF ÖDÜL SİSTEMİ
    void GiveAggressiveRewards()
    {
        if (opponent == null) return;

        float currentDistance = Mathf.Abs(opponent.transform.position.x - transform.position.x);

        // YAKLAŞMA ÖDÜLÜ (BÜYÜK)
        if (currentDistance < lastDistanceToOpponent)
        {
            consecutiveApproachCount++;
            
            if (currentDistance < 2f)
            {
                brain.Reward(0.5f); // ÇOK YAKIN - BÜYÜK ÖDÜL
            }
            else if (currentDistance < 4f)
            {
                brain.Reward(0.3f); // ORTA MESAFE - ORTA ÖDÜL
            }
            else
            {
                brain.Reward(0.1f); // UZAK - KÜÇÜK ÖDÜL
            }
        }
        // UZAKLAŞMA CEZASI (BÜYÜK)
        else if (currentDistance > lastDistanceToOpponent)
        {
            consecutiveApproachCount = 0;
            
            if (currentDistance > 6f)
            {
                brain.Punish(0.4f); // ÇOK UZAK - BÜYÜK CEZA
            }
            else
            {
                brain.Punish(0.2f); // ORTA - ORTA CEZA
            }
        }

        // SÜREKLİ YAKLAŞMA BONUS ÖDÜLÜ
        if (consecutiveApproachCount > 5)
        {
            brain.Reward(0.3f); // AGRESİF OYUN TARZINA ÖDÜL
            consecutiveApproachCount = 0;
        }

        lastDistanceToOpponent = currentDistance;
    }

    public List<float> CollectInputs()
    {
        if (opponent == null || !opponent._isAlive)
            return new List<float> { 0.5f, 0.5f, 0.33f, 0f, _isGrounded ? 1f : 0f };
    
        // MESAFE (0-1 arası)
        float distX = Mathf.Abs(opponent.transform.position.x - transform.position.x);
        float normalizedDist = Mathf.Clamp(distX / 8f, 0f, 1f);
        
        // YÖN (0 = sol, 1 = sağ) - ÇOK ÖNEMLİ!
        float direction = opponent.transform.position.x > transform.position.x ? 1f : 0f;
    
        return new List<float> {
            float.Parse(normalizedDist.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)),
            direction, // YENİ: Rakip hangi yönde?
            float.Parse(((float)lives / 3f).ToString("F2", System.Globalization.CultureInfo.InvariantCulture)),
            float.Parse(((float)opponent.lives / 3f).ToString("F2", System.Globalization.CultureInfo.InvariantCulture)),
            _isGrounded ? 1f : 0f
        };
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (trainingMode && _isAttacking && other.CompareTag("Enemy"))
        {
            Enemy_sc enemy = other.GetComponent<Enemy_sc>();
            if (enemy != null && enemy != this)
            {
                Debug.Log($" {gameObject.name} -> {enemy.name} VURDU!");
                enemy.Damage();
            }
        }
        else if (!trainingMode && _isAttacking && other.CompareTag("Player"))
        {
            other.GetComponent<Player_sc>()?.Damage();
        }
    }

    void OnCollisionEnter2D(Collision2D other)
    {
        if (other.gameObject.CompareTag("Ground"))
        {
            _isGrounded = true;
        }
    }

    // HASAR - BÜYÜK ÖDÜL/CEZA
    public void Damage()
    {
        if (!_isAlive) return;
    
        lives--;
        Debug.Log($" {name} hasar aldı! Can: {lives}");
    
        if (brain != null)
            brain.Punish(1.0f); // 0.3 → 1.0 (HASAR CEZASI)
    
        if (opponent != null && opponent.brain != null)
            opponent.brain.Reward(2.0f); // 0.5 → 2.0 (VURUŞ ÖDÜLÜ)
    
        if (lives <= 0)
        {
            _isAlive = false;
        
            if (_anim != null)
                _anim.SetBool("isAlive", false);
        
            horizontalInput = 0;
        
            if (_rb != null)
                _rb.velocity = Vector2.zero;
        
            Debug.Log($" {name} ÖLDÜ!");
        
            if (brain != null)
                brain.Punish(5.0f); // 2 → 5 (ÖLÜM CEZASI)
        
            if (opponent != null && opponent.brain != null)
                opponent.brain.Reward(10.0f); // 3 → 10 (KAZANMA ÖDÜLÜ)
        
            if (TrainingSceneManager_sc.Instance != null)
            {
                TrainingSceneManager_sc.Instance.OnEnemyDied(this);
            }
        }
    }

    private bool _isAttacking = false;

    public void Attack()
    {
        if (_isAttacking || !_isAlive) return;
        
        _isAttacking = true;
        
        if (_attackHitbox != null)
            _attackHitbox.enabled = true;
        
        if (_anim != null)
            _anim.SetBool("isAttacking", true);
        
        StartCoroutine(AttackRoutine());
    }

    IEnumerator AttackRoutine()
    {
        yield return new WaitForSeconds(_attackSuresi);
        
        if (_attackHitbox != null)
            _attackHitbox.enabled = false;
        
        if (_anim != null)
            _anim.SetBool("isAttacking", false);
        
        _isAttacking = false;
    }

    public void Jump()
    {
        if (!_isGrounded || !_isAlive) return;
        
        _rb.AddForce(Vector2.up * 7f, ForceMode2D.Impulse);
        _isGrounded = false;
        
        if (_anim != null)
            _anim.SetTrigger("isJumping");
    }

    public void FullReset()
    {
        _isAlive = true;
        lives = 3;
        horizontalInput = 0f;
        _isGrounded = true;
        _isAttacking = false;
        episodeTimer = 0f;
        rewardTimer = 0f;
        lastDistanceToOpponent = 999f;
        consecutiveIdleCount = 0;
        consecutiveApproachCount = 0;
    
        if (_anim != null)
        {
            _anim.SetBool("isAlive", true);
            _anim.SetBool("isAttacking", false);
            _anim.Rebind();
            _anim.Update(0f);
        }
    
        if (_rb != null)
        {
            _rb.velocity = Vector2.zero;
            _rb.angularVelocity = 0f;
        }
    
        if (brain != null)
        {
            brain.lastAction = -1;
            brain.lastInputs = null;
        }
    }
}

