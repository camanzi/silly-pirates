using System;
using System.Collections.Generic;
using UnityEngine;

public class HealthController : MonoBehaviour, IDamageable
{
    [SerializeField] private TurnAgentDataSO _agentData;
    [SerializeField] private float _standaloneMaxHp;
    [SerializeField] private List<HealthBehaviorSO> _baseBehaviors;
    [SerializeField] private DamageEventChannel _showDamageUIEventChannel;

    private List<HealthBehaviorSO> _behaviors = new();
    private readonly List<IOnTurnStart> _turnStartHandlers = new();
    private float _currentHp;

    public float CurrentHp => _currentHp;
    public float MaxHp => _agentData != null ? _agentData.MaxHp : _standaloneMaxHp;
    public bool IsAlive => _currentHp > 0f;

    /// <summary>The live behaviors (base clones + runtime additions), in the order TakeDamage runs them.</summary>
    public IReadOnlyList<HealthBehaviorSO> Behaviors => _behaviors;

    /// <summary>
    /// Appends the <see cref="DamageRule"/>s of every behavior, in pipeline order: fed to
    /// <see cref="DamagePrediction.Predict"/> they reproduce what <see cref="TakeDamage"/> would do now.
    /// </summary>
    public void AppendDamageRules(List<DamageRule> rules)
    {
        for (int i = 0; i < _behaviors.Count; i++) _behaviors[i].AppendDamageRules(rules, this);
    }

    public event Action<float> OnHpChanged;
    public event Action OnDeath;
    public event Action OnRevive;
    public event Action OnTakeDamage;
    public event Action OnHealReceived;

    private void Awake()
    {
        if (_agentData == null)
            _agentData = GetComponent<ITurnAgent>()?.AgentData;

        for (int i = 0; i < _baseBehaviors.Count; i++) _behaviors.Add(Instantiate(_baseBehaviors[i]));
        _currentHp = MaxHp;
        OnHpChanged?.Invoke(_currentHp);
    }

    private void OnEnable()
    {
        for (int i = 0; i < _behaviors.Count; i++) _behaviors[i].OnEquip(this);
    }

    private void OnDisable()
    {
        for (int i = 0; i < _behaviors.Count; i++) _behaviors[i].OnUnequip(this);
    }

    public void TakeDamage(DamagePayload payload)
    {
        if (!IsAlive) return;
        float originalAmount = payload.Amount;
        for (int i = 0; i < _behaviors.Count; i++) payload = _behaviors[i].ModifyIncomingDamage(payload);
        payload.ResistanceMultiplier = originalAmount > 0f ? payload.Amount / originalAmount : 1f;
        ApplyDamage(payload);
    }

    /// <summary>
    /// Adds a behavior at runtime. The caller passes an ALREADY cloned instance (Instantiate) and stays
    /// its owner: <see cref="RemoveBehavior"/> unmounts exactly that instance and never the _baseBehaviors.
    /// There are deliberately no overloads by type or by index, precisely so that one of the character's
    /// base behaviors cannot be removed by mistake.
    /// </summary>
    public void AddBehavior(HealthBehaviorSO instance)
    {
        if (instance == null || _behaviors.Contains(instance)) return;
        _behaviors.Add(instance);
        instance.OnEquip(this);
    }

    public void RemoveBehavior(HealthBehaviorSO instance)
    {
        if (instance == null || !_behaviors.Remove(instance)) return;
        instance.OnUnequip(this);
        // Destroy is not allowed outside Play (EditMode tests): there the runtime clone goes immediately.
        // DestroyImmediate never deletes an asset here, since allowDestroyingAssets stays false.
        if (Application.isPlaying) Destroy(instance);
        else DestroyImmediate(instance);
    }

    public void Heal(float amount)
    {
        if (!IsAlive) return;
        for (int i = 0; i < _behaviors.Count; i++) amount = _behaviors[i].ModifyHeal(amount);
        ApplyHeal(amount);
    }

    public void Revive(float hpAmount)
    {
        if (IsAlive) return;
        _currentHp = Mathf.Clamp(hpAmount, 1f, MaxHp);
        OnHpChanged?.Invoke(_currentHp);
        OnRevive?.Invoke();
    }

    private void ApplyDamage(DamagePayload payload)
    {
        if (payload.Amount < 0f)
        {
            _showDamageUIEventChannel?.RaiseEvent(new DamageEvent { Payload = payload, WorldPosition = transform.position });
            ApplyHeal(-payload.Amount);
            return;
        }
        _currentHp = Mathf.Max(0f, _currentHp - payload.Amount);
        OnHpChanged?.Invoke(_currentHp);
        bool died = _currentHp <= 0f;
        for (int i = 0; i < _behaviors.Count; i++)
        {
            _behaviors[i].OnDamageTaken(this, payload);
            if (died) _behaviors[i].OnDeath(this);
        }
        _showDamageUIEventChannel?.RaiseEvent(new DamageEvent { Payload = payload, WorldPosition = transform.position });

        if (died)
        {
            OnDeath?.Invoke();
        } else
        {
            OnTakeDamage?.Invoke();
        }
    }

    private void ApplyHeal(float amount)
    {
        if (amount < 0f) { ApplyDamage(new DamagePayload(-amount)); return; }
        _currentHp = Mathf.Min(MaxHp, _currentHp + amount);
        OnHpChanged?.Invoke(_currentHp);
        for (int i = 0; i < _behaviors.Count; i++) _behaviors[i].OnHealReceived(this, amount);
        OnHealReceived?.Invoke();
    }

    public void OnTurnStart()
    {
        _turnStartHandlers.Clear();
        for (int i = 0; i < _behaviors.Count; i++)
            if (_behaviors[i] is IOnTurnStart h) _turnStartHandlers.Add(h);
        foreach (var h in _turnStartHandlers) h.OnTurnStart();
    }
}
