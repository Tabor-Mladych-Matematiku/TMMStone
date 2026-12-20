using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UI;
using CardData;

namespace CardGame
{
    public abstract class TableActor : GameActor
    {
        [SerializeField] protected Image HighlightRim;
        protected Color highlightColor;
        protected Color attkColor;
        protected Color defaultColor;
        [SerializeField] protected Image graphic;
        public Card Original {get;protected set;}

        public virtual void OnMouseEnter()
        {
            if (GameManager.Instance.cursor == null)
            {
                Original.HighlightCard();
            }
        }
        public virtual void OnMouseExit()
        {
            Original.DeHighlightCard();
            HighlightRim.color = defaultColor;
            if (GameManager.Instance.highlightedActor == this)
                GameManager.Instance.highlightedActor = null;
        }
        public virtual void OnMouseDown()
        {
            if (GravePreviewUI.IsOpen) return;
            if (GameManager.Instance.cursor is Card card && card.IsChoosingPlayTarget)
                card.ChoosePlayTarget(this);
        }
        public virtual void Initialize(Card c)
        {
            Original = c;
            CardArt.Load(CardArt.PlainAddress(c.expansion, c.cardname), sprite =>
            {
                if (this != null && sprite != null) graphic.sprite = sprite;
            });
            expansion = c.expansion;
            cardTags = new HashSet<CardTag>(c.cardTags);
        }
    }
    public abstract class DamageableActor : TableActor
    {
        internal override void Awake() { base.Awake(); if (graphic != null) baseColor = graphic.color; }
        public abstract void Damage(int ammount);
        public abstract void Heal(int ammount);
        protected virtual bool IsRemoved => false;
        private bool immune;
        public bool Immune
        {
            get => immune;
            set { if (!IsRemoved) immune = value; }
        }
        private bool f = false;
        Color frozenColor = new(0.1f, 0.1f, 1, 1);//This would/will be handled differently in the future
        Color baseColor;
        public bool Frozen
        {
            get => f; set
            {
                if (IsRemoved) return;
                if (graphic != null) graphic.color = value ? frozenColor : baseColor;
                f = value;
            }
        }
    }

    public class Minion : DamageableActor
    {
        public int CardID => Original.ID;
        private static readonly Color AttackReadyColor = new(0f, 1f, 0f, 1f);
        private int h = 0;
        private int a = 0;
        private bool isDying;
        protected override bool IsRemoved => isDying;
        [SerializeField] private RectTransform visuals;
        private Image attackReadyOutline;
        private Image shieldOverlay;
        private bool shielded;
        [SerializeField] TextMeshProUGUI AttackLabel;
        [SerializeField] TextMeshProUGUI HealthLabel;

        [SerializeField] AudioClip attackSound;

        public event EventHandler<SummonedEventArgs> OnSelfSummoned;
        public event EventHandler<TargetedEventEventArgs> OnBeforeAttack;
        public event EventHandler<TargetedEventEventArgs> OnAfterAttack;
        public event EventHandler<DamageDealtEventArgs> OnCombatDamageDealt;
        public event EventHandler OnDeath;
        // Cleanup notification only; death effects must not subscribe to this event.
        public event EventHandler OnRemovedWithoutDeath;
        public event EventHandler OnHealed;
        public event EventHandler OnDamaged;
        public bool Shielded
        {
            get => shielded;
            set
            {
                if (isDying) return;
                shielded = value;
                RefreshShieldOverlay();
            }
        }
        public class TargetedEventEventArgs
        {
            public GameActor target;
        }
        public class SummonedEventArgs
        {
            public IReadOnlyList<int> Choices = Array.Empty<int>();
        }
        public class DamageDealtEventArgs : EventArgs
        {
            public DamageDealtEventArgs(DamageableActor target, int amount)
            {
                Target = target;
                Amount = amount;
            }

            public DamageableActor Target { get; }
            public int Amount { get; }
        }
        //Health on card
        private int baseHealth;
        private int mh;
        //Current max Health
        public int MaxHealth
        {
            get => mh; set
            {
                if (isDying) return;
                mh = value;
                h = math.min(h, mh);
            }
        }
        //Curent Health
        public int Health
        {
            get => h;
            set
            {
                if (isDying) return;
                h = value;
                if (HealthLabel != null) HealthLabel.text = h.ToString();
                if (value <= 0) Death();
            }
        }
        //On Silence and such
        public void ResetMaxHealth()
        {
            MaxHealth = baseHealth;
        }
        public override void Heal(int ammount)
        {
            if (isDying) return;
            if (ammount <0) throw new ArgumentException("Ammount must be greater or equal to 0");
            try
            {
                checked
                {
                    Health = math.min(Health + ammount, MaxHealth);
                }
            }
            catch (OverflowException)
            {
                Health = MaxHealth;
            }
            if (ammount > 0) OnHealed?.Invoke(this, new());
        }
        public override void Damage(int ammount)
        {
            if (isDying) return;
            if (ammount < 0) throw new ArgumentException("Ammount must be greater or equal to 0");
            if (ammount == 0 || Immune) return;

            if (Shielded)
            {
                Shielded = false;
                return;
            }

            h = checked(h - ammount);
            if (HealthLabel != null) HealthLabel.text = h.ToString();
            OnDamaged?.Invoke(this, EventArgs.Empty);
            if (h <= 0) Death();
        }
        internal override void Awake()
        {
            base.Awake();
            if (graphic == null) return;
            defaultColor = HighlightRim.color;
            highlightColor = new(defaultColor.r, defaultColor.g, defaultColor.b, 0.8f);
            attkColor = new(defaultColor.g, defaultColor.r, defaultColor.b, 0.8f);//Interesting choice but ok
            CreateShieldOverlay();
            CreateAttackReadyOutline();
        }

        private void CreateShieldOverlay()
        {
            GameObject overlayObject = new("ShieldOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            overlayObject.layer = gameObject.layer;
            overlayObject.transform.SetParent(graphic.transform.parent, false);
            overlayObject.transform.SetSiblingIndex(graphic.transform.GetSiblingIndex() + 1);

            RectTransform overlayRect = overlayObject.GetComponent<RectTransform>();
            RectTransform graphicRect = graphic.rectTransform;
            overlayRect.anchorMin = graphicRect.anchorMin;
            overlayRect.anchorMax = graphicRect.anchorMax;
            overlayRect.pivot = graphicRect.pivot;
            overlayRect.anchoredPosition = graphicRect.anchoredPosition;
            overlayRect.sizeDelta = graphicRect.sizeDelta;
            overlayRect.localRotation = graphicRect.localRotation;
            overlayRect.localScale = graphicRect.localScale;

            shieldOverlay = overlayObject.GetComponent<Image>();
            shieldOverlay.color = new Color(1f, 0.85f, 0f, 0.35f);
            shieldOverlay.raycastTarget = false;
            RefreshShieldOverlay();
        }

        private void RefreshShieldOverlay()
        {
            if (shieldOverlay != null) shieldOverlay.enabled = shielded;
        }

        private void CreateAttackReadyOutline()
        {
            GameObject outlineObject = new("AttackReadyOutline", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            outlineObject.layer = gameObject.layer;
            outlineObject.transform.SetParent(graphic.transform.parent, false);
            outlineObject.transform.SetSiblingIndex(0);

            RectTransform outlineRect = outlineObject.GetComponent<RectTransform>();
            RectTransform graphicRect = graphic.rectTransform;
            outlineRect.anchorMin = graphicRect.anchorMin;
            outlineRect.anchorMax = graphicRect.anchorMax;
            outlineRect.pivot = graphicRect.pivot;
            outlineRect.anchoredPosition = graphicRect.anchoredPosition;
            outlineRect.sizeDelta = graphicRect.sizeDelta + new Vector2(0.8f, 0.8f);

            attackReadyOutline = outlineObject.GetComponent<Image>();
            attackReadyOutline.color = AttackReadyColor;
            attackReadyOutline.raycastTarget = false;
            attackReadyOutline.enabled = false;
        }
        public void Death()
        {
            if (isDying) return;

            CardSlot slot = GetComponentInParent<CardSlot>();
            if (slot == null) return;

            BeginRemoval(slot);
            slot.RemoveMinion(this);
            OnDeath?.Invoke(this, new());
            GameManager.Instance.InvokeMinionDied(this);
        }
        public void RemoveWithoutDeath(bool destroyCard = false)
        {
            if (isDying) return;
            CardSlot slot = GetComponentInParent<CardSlot>();
            if (slot == null) return;

            BeginRemoval(slot);
            OnRemovedWithoutDeath?.Invoke(this, EventArgs.Empty);
            if (!destroyCard)
            {
                slot.RemoveActor(this);
                return;
            }
            //This is used when we stole the card and need to get rid of the original copy (like when hrnek steals a minion - it needs to destroy the minion and the card, but it does not put anything in the graveyard)
            transform.SetParent(null);
            Card card = slot.PopCard();
            gameObject.SetActive(false);
            card.gameObject.SetActive(false);
            GameManager.DestroyGamePiece(gameObject);
            GameManager.DestroyGamePiece(card.gameObject);
        }

        private void BeginRemoval(CardSlot slot)
        {
            isDying = true;
            backupOwner = slot.Owner;
            foreach (CardScriptBase script in GetComponents<CardScriptBase>())
                script.UnsubscribeFromGameManager();

            GameManager game = GameManager.Instance;
            if (game.IsSimulation) return;

            if (HighlightRim != null) HighlightRim.enabled = false;
            if (attackReadyOutline != null) attackReadyOutline.enabled = false;
            game.PresentMinionRemoval(this, visuals);
            if (visuals != null) visuals.gameObject.SetActive(false);
            if (TryGetComponent(out Collider2D collider)) collider.enabled = false;
        }

        internal void TransferControl(CardSlot destination, bool allowImmediateAttack)
        {
            CardSlot source = GetComponentInParent<CardSlot>();
            Card card = source.PopCard();
            destination.PlaceCard(card);
            card.transform.localPosition = Vector3.zero;
            card.backupOwner = destination.Owner;
            transform.SetParent(destination.transform, false);
            transform.localPosition = Vector3.zero;
            backupOwner = destination.Owner;
            attacksRemaining = allowImmediateAttack && !Frozen ? AttackCount : 0;
            RefreshAttackOutline();
        }

        private int baseAttack;
        private int DynamicAttackModifier
        {
            get
            {
                int total = 0;
                foreach (CardScriptBase script in GetComponents<CardScriptBase>())
                    total += script.DynamicAttackModifier;
                return total;
            }
        }
        public int Attack
        {
            get => math.max(0, a + DynamicAttackModifier);
            set
            {
                if (isDying) return;
                a = math.max(0, value);
                RefreshAttack();
            }
        }
        public void RefreshAttack()
        {
            if (AttackLabel != null) AttackLabel.text = Attack.ToString();
            RefreshAttackOutline();
        }
        public void ResetAttack()
        {
            Attack = baseAttack;
        }
        public void Buff(int attack, int health)
        {
            if (isDying) return;
            a = math.max(0, a + attack);
            RefreshAttack();
            MaxHealth += health;
            Health += health;
        }

        private int attacksRemaining;
        public bool CanAttack => !isDying && attacksRemaining > 0;
        public int AttackCount
        {
            get
            {
                int? attackCount = null;
                foreach (CardScriptBase script in GetComponents<CardScriptBase>())
                {
                    attackCount = attackCount.HasValue
                        ? Math.Max(attackCount.Value, script.AttackCount)
                        : script.AttackCount;
                }

                return Math.Max(0, attackCount ?? 1);
            }
        }
        public void Charge()
        {
            if (isDying) return;
            attacksRemaining = Math.Max(attacksRemaining, AttackCount);
            RefreshAttackOutline();
        }

        public override void Initialize(Card c)
        {
            base.Initialize(c);
            c.Hidden = false;
            Attack = c.stats[0];
            baseAttack = c.stats[0];
            Health = c.stats[1];
            MaxHealth = c.stats[1];
            baseHealth = c.stats[1];
            attacksRemaining = 0;
            RefreshAttackOutline();
        }

        public override void OnMouseDown()
        {
            if (isDying || GravePreviewUI.IsOpen) return;
            if (GameManager.Instance.cursor is Card card && card.IsChoosingPlayTarget)
            {
                card.ChoosePlayTarget(this);
                return;
            }
            if (!GameManager.Instance.OnTurn || transform.parent.GetComponent<CardSlot>().Owner == GameManager.P.P2 || Attack == 0) return;//We must be on turn and we must be owner
            if (!CanAttack) return;//"That minion cannot attack yet!"
            GameManager.Instance.cursor = this;

        }
        public void OnMouseUp()
        {
            if (GameManager.Instance.cursor != this) return;
            if (GameManager.Instance.highlightedActor != null)
            {
                GameManager.Instance.OnUIMinionAttack(GetComponentInParent<CardSlot>().index, GameManager.Instance.HighlightedActorIndex);
            }
            transform.localPosition = Vector3.zero;
            GameManager.Instance.cursor = null;
            GameManager.Instance.ClearHighlights();

        }
        public override void OnMouseEnter()
        {
            if (isDying) return;
            base.OnMouseEnter();
            if (GameManager.Instance.cursor != null)
            {
                //This is being targetted by a card
                if (GameManager.Instance.cursor is Card h && h.Targetted && h.IsTargetValid(this))
                {
                    GameManager.Instance.highlightedActor = this;
                    HighlightRim.color = highlightColor;
                }
                //This is being targetted by attack
                else if (GameManager.Instance.cursor is Minion m && Owner == GameManager.P.P2 && m.IsTargetValid(this))
                {
                    GameManager.Instance.highlightedActor = this;
                    HighlightRim.color = attkColor;
                }
            }
            //Can this attack someone?
            else if (GameManager.Instance.OnTurn && Owner == GameManager.P.P1 && CanAttack && Attack != 0)
                HighlightRim.color = highlightColor;
        }

        private void RefreshAttackOutline()
        {
            if (attackReadyOutline == null || GameManager.Instance == null) return;

            attackReadyOutline.enabled = CanAttackNow;
        }

        public bool CanAttackNow => GameManager.Instance != null
                && GameManager.Instance.OnTurn
                && Owner == GameManager.P.P1
                && CanAttack
                && Attack != 0;

        public bool IsTargetValid(TableActor target)
        {
            if (isDying || target == null || target.Owner == Owner || target is Minion minion && !minion.Alive()) return false;

            foreach (Minion enemy in GameManager.Instance.GetAllMinionsOwnedBy(Owner.Other()))
            {
                if (enemy.HasTaunt) return target is Minion targetMinion && targetMinion.HasTaunt;
            }

            return true;
        }
        public bool HasTaunt
        {
            get
            {
                foreach (CardScriptBase script in GetComponents<CardScriptBase>())
                    if (script.Taunt) return true;

                return false;
            }
        }
        public bool ImmuneToAttackDamage
        {
            get
            {
                foreach (CardScriptBase script in GetComponents<CardScriptBase>())
                    if (script.ImmuneToAttackDamage) return true;

                return false;
            }
        }
        public bool CanAwake()
        {
            if (Frozen)
            {
                Frozen = false;
                return false;
            }
            return true;
        }
        public override void StartTurn(bool onTurn)
        {
            if (isDying) return;
            base.StartTurn(onTurn);
            if (isDying) return;
            if (GameManager.Instance.PlayerOnTurn == Owner)
                attacksRemaining = CanAwake() ? AttackCount : 0;//Cannot use onTurn cuz we also need to know if the minion is owned by the player who is on turn
            RefreshAttackOutline();
        }

        public override void EndTurn(bool onTurn)
        {
            if (!isDying) base.EndTurn(onTurn);
        }

        public void AttackAction(Minion oppminion)
        {
            if (!IsTargetValid(oppminion)) return;
            ResolveAttack(oppminion);
        }
        public void AttackAction(Face face)
        {
            if (!IsTargetValid(face)) return;
            ResolveAttack(face);
        }
        // Forced attacks can hit allies and bypass Taunt and the normal attack allowance,
        // but Frozen is an explicit prohibition and is not consumed by the failed attempt.
        public void ForceAttack(Minion target)
        {
            if (target == null || target == this || !Alive() || !target.Alive() || Frozen) return;
            ResolveAttack(target, consumeAttack: false);
        }

        private void ResolveAttack(DamageableActor initialTarget, bool consumeAttack = true)
        {
            TargetedEventEventArgs attackEvent = new() { target = initialTarget };
            OnBeforeAttack?.Invoke(this, attackEvent);
            GameManager.Instance.InvokeBeforeAttack(this, attackEvent);
            if (!Alive()) return;

            if (attackEvent.target is not DamageableActor target || target is Minion removed && !removed.Alive()) return;

            if (consumeAttack) attacksRemaining = Math.Max(0, attacksRemaining - 1);
            RefreshAttackOutline();
            int outgoingDamage = Attack;
            if (target is Minion targetMinion && !ImmuneToAttackDamage)
            {
                int retaliationDamage = targetMinion.Attack;
                Damage(retaliationDamage);
                if (retaliationDamage > 0)
                    targetMinion.OnCombatDamageDealt?.Invoke(targetMinion, new(this, retaliationDamage));
            }
            target.Damage(outgoingDamage);
            if (outgoingDamage > 0)
                OnCombatDamageDealt?.Invoke(this, new(target, outgoingDamage));
            if (!GameManager.Instance.IsSimulation) audioSource.PlayOneShot(attackSound);
            OnAfterAttack?.Invoke(this, attackEvent);
            GameManager.Instance.InvokeAfterAttack(this, target);
            //TODO visuals
        }

        public bool Alive()
        {
            return !isDying && Health > 0;
        }

        internal void Summoned(int[] choices = null)
        {
            OnSelfSummoned?.Invoke(this, new() { Choices = choices ?? Array.Empty<int>() });
        }
    }
}
