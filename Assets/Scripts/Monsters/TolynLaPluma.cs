using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class TolynLaPluma : MonoBehaviour
{
    public float followDistance = 8f;
    public float maxDistanceFromSpawn = 20f;
    public float movementSpeed = 4f;

    public GameObject disappearanceEffect; // Objeto de efecto de desaparición (debe contener una animación)

    private Transform playerTransform;
    private float nextHeroCheck;
    private Vector3 spawnPoint;
    private bool isFollowingPlayer;
    private bool isMoving;

    public float stoppingDistance = 1.5f; // Distancia de detención antes de la colisión

    public string monsterName = "Tolyn, la Pluma";
    public string attackStateName = "SlashMelee1H"; // Name of the attack state in this monster's Animator
    private bool warnedMissingState;

    private Quaternion textBaseRotation = Quaternion.identity;
    private Transform healthCanvasTransform;
    private Quaternion healthBaseRotation = Quaternion.identity;
    private Vector3 textBaseOffset;
    private Vector3 healthBaseOffset;
    private TextMeshPro textMeshPro;
    private Animator animator;

    private Transform characterTransform;

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
    }

    private void Start()
    {
        textMeshPro = GetComponentInChildren<TextMeshPro>();
        if (textMeshPro != null)
        {
            textBaseRotation = textMeshPro.transform.rotation;
            textBaseOffset = Quaternion.Inverse(transform.rotation) * (textMeshPro.transform.position - transform.position);
        }

        Monsters monsterData = GetComponent<Monsters>();
        if (monsterData != null && monsterData.healthBar != null)
        {
            Canvas healthCanvas = monsterData.healthBar.GetComponentInParent<Canvas>();
            if (healthCanvas != null)
            {
                healthCanvasTransform = healthCanvas.transform;
                healthBaseRotation = healthCanvasTransform.rotation;
                healthBaseOffset = Quaternion.Inverse(transform.rotation) * (healthCanvasTransform.position - transform.position);
            }
        }
        playerTransform = LocalHero.Get();
        spawnPoint = transform.position;
        isFollowingPlayer = false;
        isMoving = true;
        characterTransform = transform;
    }

    private void Update()
    {
        // Actualiza el nombre del monstruo en el TextMeshPro
        // Sigue siempre a TU heroe, aunque cambies de personaje o se pierda la referencia
        if (playerTransform == null || !playerTransform.gameObject.activeInHierarchy || Time.time >= nextHeroCheck)
        {
            nextHeroCheck = Time.time + 0.5f;
            Transform hero = LocalHero.Get();
            if (hero != null) playerTransform = hero;
        }
        if (playerTransform == null) return;

        textMeshPro.text = monsterName;
        
        float distanceToPlayer = Vector3.Distance(transform.position, playerTransform.position);
        float distanceFromSpawn = Vector3.Distance(transform.position, spawnPoint);

        if (isFollowingPlayer)
        {
            if (distanceToPlayer > followDistance)
            {
                isFollowingPlayer = false;
                animator.SetBool("Run", false);
            }
            else
            {
                Vector3 direction = (playerTransform.position - transform.position).normalized;
                if (isMoving && distanceToPlayer > stoppingDistance)
                {
                    transform.position += direction * movementSpeed * Time.deltaTime;
                    animator.SetBool("Run", true);

                    if (direction.x > 0)
                    {
                        characterTransform.rotation = Quaternion.Euler(0f, 0f, 0f); // Sin rotación
                    }
                    else if (direction.x < 0)
                    {
                        characterTransform.rotation = Quaternion.Euler(0f, 180f, 0f); // Rotación en Y para voltear el personaje
                    }
                }
            }
        }
        else if (distanceToPlayer < followDistance)
        {
            isFollowingPlayer = true;
        }

        if (distanceFromSpawn > maxDistanceFromSpawn)
        {
            PlayDisappearanceEffect();
            transform.position = spawnPoint;
            animator.SetBool("Run", false);
        }
    }

    private void PlayDisappearanceEffect()
    {
        if (disappearanceEffect != null)
        {
            Instantiate(disappearanceEffect, transform.position, Quaternion.identity);
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            isMoving = false;
        }
    }

    private void OnCollisionExit(Collision collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            isMoving = true;
        }
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (collision.CompareTag("Monster"))
        {
            Vector2 avoidanceDirection = (transform.position - collision.transform.position).normalized;
            Vector3 newPosition = transform.position + (Vector3)avoidanceDirection * movementSpeed * Time.deltaTime;
            if (!Physics2D.OverlapCircle(newPosition, 0.5f, LayerMask.GetMask("Monsters")))
            {
                transform.position = newPosition;
            }
        }
    }

    private MonsterAttack myAttack;

    private void OnEnable()
    {
        myAttack = GetComponent<MonsterAttack>();
        if (myAttack == null) myAttack = GetComponentInParent<MonsterAttack>();
        if (myAttack != null) myAttack.OnAttackPerformed += PlayAnimation;
        else Debug.LogWarning(monsterName + ": no MonsterAttack found on this monster.", this);
    }

    private void OnDisable()
    {
        if (myAttack != null) myAttack.OnAttackPerformed -= PlayAnimation;
    }

    // Keep the name text and health bar upright AND in the same spot above the
    // monster when the body flips to face left.
    private void LateUpdate()
    {
        if (textMeshPro != null)
        {
            textMeshPro.transform.rotation = textBaseRotation;
            textMeshPro.transform.position = transform.position + textBaseOffset;
        }
        if (healthCanvasTransform != null)
        {
            healthCanvasTransform.rotation = healthBaseRotation;
            healthCanvasTransform.position = transform.position + healthBaseOffset;
        }
    }

    private void PlayAnimation()
    {
        if (animator == null) return;

        int stateHash = Animator.StringToHash(attackStateName);
        if (!animator.HasState(0, stateHash))
        {
            if (!warnedMissingState)
            {
                warnedMissingState = true;
                Debug.LogWarning(monsterName + ": the Animator has no state named '" + attackStateName + "'. Set 'Attack State Name' in the Inspector.", this);
            }
            return;
        }

        animator.Play(stateHash, 0);
    }
}