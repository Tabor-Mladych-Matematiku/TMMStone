using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CardData;
using System.Reflection;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;
using TMPro;

namespace CardGame
{
    [RequireComponent(typeof(AudioSource))]
    public abstract class GameActor : MonoBehaviour
    {
        public class TurnEventArgs
        {
            public TurnEventArgs(bool onTurn) => OnTurn = onTurn;
            public bool OnTurn { get; private set; }
            public GameManager.P Player => OnTurn ? GameManager.P.P1 : GameManager.P.P2;
        }
        public event EventHandler<TurnEventArgs> OnStartTurn;
        public event EventHandler<TurnEventArgs> OnEndTurn;
        public string expansion;
        public HashSet<CardTag> cardTags = new();
        public bool HasTag(CardTag tag) => cardTags.Contains(tag);
        public List<Func<Card, int>> manacostmod = new();
        public AudioSource audioSource;
        public GameManager.P backupOwner;//ugly as heck TODO proly make this better somehow
        public virtual GameManager.P Owner
        {
            get
            {
                CardSlot slot = GetComponentInParent<CardSlot>();
                return slot == null ? backupOwner : slot.Owner;
            }
        }
        public virtual void StartTurn(bool onTurn) => OnStartTurn?.Invoke(this, new(onTurn));
        public virtual void EndTurn(bool onTurn) => OnEndTurn?.Invoke(this, new(onTurn));

        internal virtual void Awake()
        {
            audioSource = GetComponent<AudioSource>();
        }
    }
    [RequireComponent(typeof(AudioSource))]



    [RequireComponent(typeof(Image))]
    public class Card : GameActor
    {
        public enum CardType
        {
            Minion,
            Spell,
            Field,
            Ability
        }
        public int mana;
        public int ID { get; private set; }
        public string cardname;
        public CardType cardType;
        public bool IsExperiment { get; private set; }
        Image sr;
        [SerializeField] Image playableOutline;
        [SerializeField] Image cardArt;
        [SerializeField] Image textBox;
        [SerializeField] Image classImage;
        [SerializeField] Image CardFrame;
        [SerializeField] Image attackSymbol;
        [SerializeField] Image healthSymbol;
        [SerializeField] TextMeshProUGUI manaCostLabel;
        [SerializeField] TextMeshProUGUI cardNameLabel;
        [SerializeField] TextMeshProUGUI attackLabel;
        [SerializeField] TextMeshProUGUI healthLabel;
        [SerializeField] TextMeshProUGUI cardTagsLabel;
        [SerializeField] TextMeshProUGUI effectLabel;
        public Sprite cardBack => sr.sprite;
        public Sprite ArtSprite => cardArt != null ? cardArt.sprite : null;
        public string EffectText { get; private set; }
        public string CardTagText { get; private set; }
        public string Rarity { get; private set; }
        public string CardClass { get; private set; }
        public Sprite ClassSprite { get; private set; }
        static readonly Dictionary<string, Sprite> classSpriteCache = new();
        static Sprite minionFrameSprite;
        static Sprite nonMinionFrameSprite;
        bool hidden;
        public Vector3 standardScale;
        public int[] stats;
        readonly List<Type> scriptTypes = new();
        int SlotIndex { get => GetComponentInParent<CardSlot>().index; }
        Minion playPreview;
        CardPlayContext playContext;
        Func<TableActor, bool> pendingTargetValidator;
        public bool IsChoosingPlayTarget { get; private set; }
        public Vector3 TargetingArrowOrigin => playPreview != null
            ? playPreview.transform.position
            : transform.position;

        [SerializeField] AssetReferenceGameObject MinionAddressable;
        [SerializeField] AssetReferenceGameObject FieldAddressable;
        [SerializeField] AssetReferenceGameObject EffectAddressable;
        GameObject TableActorPrefab;
        GameObject EffectPrefab;//A minion might cause an effect to happen so it is better to have it separate than all in TableActorPrefab
        private static AsyncOperationHandle<GameObject> minionPrefabHandle;
        private static AsyncOperationHandle<GameObject> fieldPrefabHandle;
        private static AsyncOperationHandle<GameObject> effectPrefabHandle;

        public AudioClip cardPlaced;
        public bool Targetted { get; private set; } = false;
        public bool Hidden
        {
            get => hidden; set
            {
                hidden = value;
                foreach (Transform child in transform)
                    child.gameObject.SetActive(!hidden);
            }
        }

        public event EventHandler OnDiscardEvent;
        public event EventHandler<CardPlayedEventArgs> OnSelfPlayed;
        public class CardPlayedEventArgs
        {
            public CardPlayedEventArgs(CardType type, GameActor target, int[] choices = null)
            { Target = target; cardType = type; Choices = choices ?? Array.Empty<int>(); }
            public GameActor Target { get; private set; }
            public CardType cardType { get; private set; }
            public IReadOnlyList<int> Choices { get; private set; }
        }
        /// <summary>
        /// Scripts reasign this to modify what is valid target
        /// </summary>
        public Func<TableActor, bool> TargetValidator = (_) => true;//TODO: make this a list of functions

        internal override void Awake()
        {
            base.Awake();
            sr = GetComponent<Image>();
            if (playableOutline != null) playableOutline.enabled = false;
            Hidden = hidden;
            standardScale = transform.localScale;
        }
        private void OnTransformParentChanged()
        {
            GameManager game = GameManager.Instance;
            if (game != null && !game.IsSimulation)
            {
                game.FinishCardDrawPresentation(this);
                if (game.hoveredHandCard == this && !IsInLocalHand) game.hoveredHandCard = null;
            }

            // A grave may share its pile with a deck. Restore cards when that deck draws them.
            if (sr != null && (transform.parent == null || !transform.parent.TryGetComponent<Grave>(out _)))
                sr.enabled = true;
        }
        // Start is called before the first frame update
        private void Start()
        {
            standardScale = transform.localScale;
        }
        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsSimulation) return;
            UpdateManaCost();
            UpdatePlayableOutline();
            if (GameManager.Instance.cursor != this) return;
            if (!SafeZone.InSafeZone && !Targetted && cardType == CardType.Spell)
            {
                sr.color = new(0.5f, 1, 0.5f, 1);
            }
            else sr.color = Color.white;
        }
        private void UpdatePlayableOutline()
        {
            if (playableOutline == null || GameManager.Instance == null) return;

            playableOutline.enabled = CanBePlayedFromHand;
        }

        public bool CanBePlayedFromHand
        {
            get => GameManager.Instance != null
                && !Hidden
                && IsInLocalHand
                && GameManager.Instance.OnTurn
                && GameManager.Instance.IsCardPlayable(this, GameManager.P.P1);
        }
        internal bool IsInLocalHand => transform.parent != null
            && transform.parent.TryGetComponent(out HandSlot slot) && slot.Owner == GameManager.P.P1;
        private void UpdateManaCost()
        {
            if (manaCostLabel == null || GameManager.Instance == null) return;
            UpdateManaCostLabel(manaCostLabel, GameManager.Instance.GetManaCost(this));
        }
        private void UpdateManaCostLabel(TextMeshProUGUI label, int currentManaCost)
        {
            label.text = currentManaCost.ToString();
            label.color = currentManaCost < mana ? Color.green : currentManaCost > mana ? Color.red : Color.white;
        }
        public Card Initialize(CardData.CardData data, int id = -1, bool loadGameplay = true)
        {
            ID = id;
            mana = data.cost;
            cardname = data.name;
            Rarity = data.rarity;
            CardClass = data.Class;
            bool forecast = GameManager.Instance?.IsForecast == true;
            if (!forecast) ClassSprite = LoadClassSprite(CardClass);
            cardTags = new HashSet<CardTag>(data.tags);
            string tags = string.Join(", ", cardTags);
            CardTagText = string.IsNullOrEmpty(tags) ? data.displayType : $"{data.displayType} - {tags}";
            stats = null;
            IsExperiment = false;
            switch (data.type)
            {
                case "Token":
                case "Jednotka":
                    cardType = CardType.Minion;
                    stats = new int[2] { int.Parse(data.attack), int.Parse(data.health) };
                    break;
                case "Spelltoken":
                case "Spell":
                    cardType = CardType.Spell;
                    break;
                case "Experiment":
                    cardType = CardType.Spell;
                    IsExperiment = true;
                    break;
                case "Pole":
                    cardType = CardType.Field;
                    break;
                case "Schopnost":
                    cardType = CardType.Ability;
                    Debug.Log("Schopnost not implemented yet.");
                    break;
                default: throw new Exception("Unknown cardtype: " + data.type);
            }
            EffectText = cardType == CardType.Minion && data.names is not { Count: > 0 }
                ? string.Empty
                : data.effect;
            expansion = CDJsonUtils.expansionMapping.TryGetValue(data.expansion, out string mappedExpansion)
                ? mappedExpansion
                : "Tokeny";
            if (cardNameLabel != null) cardNameLabel.text = cardname;
            if (CardFrame != null)
                CardFrame.color = Config.RarityColors[Rarity];
            ApplyFrame(cardType, CardFrame, attackSymbol, healthSymbol);
            if (textBox != null)
                textBox.color = CardClass != null && Config.ClassColors.TryGetValue(CardClass, out Color classColor)
                    ? classColor : Config.ClassColors["Neutral"];
            if (classImage != null)
            {
                classImage.sprite = ClassSprite;
                classImage.enabled = ClassSprite != null;
            }
            if (manaCostLabel != null) UpdateManaCostLabel(manaCostLabel, mana);
            if (attackLabel != null) attackLabel.text = cardType == CardType.Minion ? data.attack : string.Empty;
            if (healthLabel != null) healthLabel.text = cardType == CardType.Minion ? data.health : string.Empty;
            if (cardTagsLabel != null) cardTagsLabel.text = CardTagText;
            if (effectLabel != null) effectLabel.text = EffectText;
            Image artImage = cardArt;
            CardArt.Load(CardArt.PlainAddress(expansion, cardname), sprite =>
            {
                if (artImage == null || sprite == null) return;
                artImage.sprite = sprite;
                if (GameManager.Instance != null && GameManager.Instance.CardHighlighter != null)
                    GameManager.Instance.CardHighlighter.RefreshArt(this);
            });

            if (!loadGameplay) return this;
            if (!forecast)
            {
                if (cardType == CardType.Minion)
                    TableActorPrefab = GameManager.Instance?.SimulationMinionPrefab
                        ?? GetLoadedSharedAsset(minionPrefabHandle, MinionAddressable);
                else if (cardType == CardType.Field)
                    TableActorPrefab = GameManager.Instance?.SimulationFieldPrefab
                        ?? GetLoadedSharedAsset(fieldPrefabHandle, FieldAddressable);
                EffectPrefab = GameManager.Instance?.SimulationEffectPrefab
                    ?? GetLoadedSharedAsset(effectPrefabHandle, EffectAddressable);
            }

            if (data.scripts != null)
            {
                Assembly asm = Assembly.Load("CardScripts");
                foreach (var script in data.names)
                {
                    Type cardScript = asm.GetType(script);
                    scriptTypes.Add(cardScript);
                    CardScriptBase component = (CardScriptBase)gameObject.AddComponent(cardScript);
                    if (component is TargetableCardScriptBase)
                        Targetted = true;
                }
            }
            return this;
        }

        public static IEnumerator PreloadSharedAssets(Card prefab, Action<float> progress = null)
        {
            yield return LoadSharedAsset(prefab.MinionAddressable, handle => minionPrefabHandle = handle,
                value => progress?.Invoke(value / 3f));
            yield return LoadSharedAsset(prefab.FieldAddressable, handle => fieldPrefabHandle = handle,
                value => progress?.Invoke((1f + value) / 3f));
            yield return LoadSharedAsset(prefab.EffectAddressable, handle => effectPrefabHandle = handle,
                value => progress?.Invoke((2f + value) / 3f));
            progress?.Invoke(1f);
        }

        private static IEnumerator LoadSharedAsset(
            AssetReferenceGameObject reference,
            Action<AsyncOperationHandle<GameObject>> setHandle,
            Action<float> progress)
        {
            AsyncOperationHandle<GameObject> handle = Addressables.LoadAssetAsync<GameObject>(reference.RuntimeKey);
            setHandle(handle);
            while (!handle.IsDone)
            {
                progress?.Invoke(handle.GetDownloadStatus().Percent);
                yield return null;
            }
            progress?.Invoke(1f);

            if (handle.Status != AsyncOperationStatus.Succeeded)
                throw new Exception($"Could not load Addressable prefab: {reference.RuntimeKey}");
        }

        private static GameObject GetLoadedSharedAsset(
            AsyncOperationHandle<GameObject> handle,
            AssetReferenceGameObject reference)
        {
            if (!handle.IsValid() || !handle.IsDone || handle.Status != AsyncOperationStatus.Succeeded)
                throw new InvalidOperationException($"Addressable prefab was used before it finished loading: {reference.RuntimeKey}");

            return handle.Result;
        }

        public static void ReleaseSharedAssets()
        {
            ReleaseSharedAsset(ref minionPrefabHandle);
            ReleaseSharedAsset(ref fieldPrefabHandle);
            ReleaseSharedAsset(ref effectPrefabHandle);
        }

        private static void ReleaseSharedAsset(ref AsyncOperationHandle<GameObject> handle)
        {
            if (handle.IsValid()) Addressables.Release(handle);
            handle = default;
        }

        public void OnDiscard() => OnDiscardEvent?.Invoke(this, new());

        /// <summary>
        /// Plays this card without paying mana. Minions are summoned into a random
        /// free slot; spells choose a random legal target. Unusable cards are discarded.
        /// </summary>
        public void PlayRandomly() => GameManager.Instance.PlayRandomly(this);

        internal int[] GetRandomChoices()
        {
            CardPlayContext context = new(this, -1, -1, automaticallySelectChoices: true);
            context.ResetReadPosition();
            foreach (CardScriptBase script in GetComponents<CardScriptBase>())
                script.OnBeforePlayed(context);
            return context.ChoiceGroups.SelectMany(group => group).ToArray();
        }

        private void OnMouseUp()
        {

            if (GameManager.Instance.cursor != this) return;// I am not holding this card.
            if (IsChoosingPlayTarget) return;
            sr.color = Color.white;
            if (SafeZone.InSafeZone)
            {
                GameManager.Instance.cursor = null;
                GameManager.Instance.ClearHighlights();
                transform.localPosition = Vector3.zero;
                return;
            }
            if (GameManager.Instance.highlightedSlot != null && cardType == CardType.Minion)//We have a targetSlot for placing things
            {
                BeginBeforePlayed(GameManager.Instance.HighlightedSlotIndex);
                return;
            }
            else if (GameManager.Instance.highlightedSlot != null && cardType == CardType.Field)
            {
                BeginBeforePlayed(-1);
                return;
            }
            else if (cardType == CardType.Spell)
            {
                if (Targetted && GameManager.Instance.highlightedActor == null)
                {
                    GameManager.Instance.cursor = null;
                    GameManager.Instance.ClearHighlights();
                    transform.localPosition = Vector3.zero;
                    return;
                }
                BeginBeforePlayed(-1);
                return;
            }
            else transform.localPosition = Vector3.zero;//Reset
            GameManager.Instance.cursor = null;//Clean cursor
            GameManager.Instance.ClearHighlights();
        }

        private void BeginBeforePlayed(int minionSlotIndex)
        {
            playContext = new CardPlayContext(this, SlotIndex, minionSlotIndex);
            if (GameManager.Instance.highlightedActor is TableActor initialTarget)
                playContext.AddInitialTarget(initialTarget, GameManager.Instance.HighlightedActorIndex);
            GameManager.Instance.ClearHighlights();
            transform.localPosition = Vector3.zero;
            ResumeBeforePlayed(playContext);
        }

        internal void ResumeBeforePlayed(CardPlayContext context)
        {
            if (playContext != context) return;
            context.ResetReadPosition();
            foreach (CardScriptBase script in GetComponents<CardScriptBase>())
            {
                if (script.OnBeforePlayed(context)) continue;
                if (!context.WaitingForInput && playContext == context) CancelBeforePlayed();
                return;
            }

            CompleteBeforePlayed(context);
        }

        private void CompleteBeforePlayed(CardPlayContext context)
        {
            int target = context.TargetIndices.Count > 0 ? context.TargetIndices[0] : -1;
            int[] choices = context.ChoiceGroups.SelectMany(group => group).ToArray();
            playContext = null;
            IsChoosingPlayTarget = false;
            pendingTargetValidator = null;
            RemovePlayPreview();
            GameManager.Instance.SetMinionTargeting(false);
            GameManager.Instance.cursor = null;

            if (cardType == CardType.Minion)
                GameManager.Instance.OnUIPlayMinion(context.CardIndex, context.MinionSlotIndex, target, choices);
            else if (cardType == CardType.Spell)
                GameManager.Instance.OnUICastSpell(context.CardIndex, target, choices);
            else
                GameManager.Instance.OnUIPlayField(context.CardIndex, choices);
        }

        public bool IsTargetValid(TableActor actor) => IsTargetValid(actor, pendingTargetValidator ?? TargetValidator);

        internal bool IsTargetValid(TableActor actor, Func<TableActor, bool> validator)
        {
            if (actor == null || actor == playPreview || actor is Minion minion && !minion.Alive()) return false;
            if (cardType == CardType.Spell)
                foreach (CardScriptBase script in actor.GetComponents<CardScriptBase>())
                    if (script.Spellproof) return false;
            return validator == null || validator(actor);
        }

        public void OnMouseDown()
        {
            if (GameManager.Instance.IsAnimatingCardDraw(this)) return;
            if (GravePreviewUI.IsOpen) return;
            if (GameManager.Instance.cursor is Card targetingCard && targetingCard.IsChoosingPlayTarget) return;
            if (!GameManager.Instance.OnTurn || transform.parent.GetComponent<HandSlot>() == null) return;//Without visuals of failure
            if (!GameManager.Instance.IsCardPlayable(this, GameManager.P.P1)) return;//Possibly with visual indication
            GameManager.Instance.cursor = this;
            GetComponent<AudioSource>().Play();
        }

        internal void RequestTarget(CardPlayContext context, Func<TableActor, bool> validator)
        {
            if (playContext != context) return;
            pendingTargetValidator = validator;
            IsChoosingPlayTarget = true;
            GameManager.Instance.SetMinionTargeting(true);
            GameManager.Instance.cursor = this;
            if (cardType == CardType.Minion && playPreview == null)
            {
                CardSlot targetSlot = GameManager.Instance.GetMinionSlot(Owner, context.MinionSlotIndex);
                playPreview = CreateMinionVisual(targetSlot, playSound: false);
            }
        }

        internal void RequestChoices(CardPlayContext context, CardChoiceRequest request)
        {
            if (playContext != context) return;
            GameManager.Instance.cursor = null;
            GameManager.Instance.SetMinionTargeting(true);
            CardChoiceUI.Show(request, choices =>
            {
                if (playContext != context) return;
                context.AddChoices(choices);
                ResumeBeforePlayed(context);
            }, CancelBeforePlayed);
        }

        public void ChoosePlayTarget(TableActor target)
        {
            if (!IsChoosingPlayTarget || !IsTargetValid(target)) return;

            GameManager.Instance.highlightedActor = target;
            int targetIndex = GameManager.Instance.HighlightedActorIndex;
            if (targetIndex < 0) return;

            IsChoosingPlayTarget = false;
            RemovePlayPreview();
            GameManager.Instance.highlightedActor = null;
            pendingTargetValidator = null;
            CardPlayContext context = playContext;
            context.AddTarget(target, targetIndex);
            ResumeBeforePlayed(context);
        }

        internal void CancelBeforePlayed()
        {
            IsChoosingPlayTarget = false;
            playContext = null;
            pendingTargetValidator = null;
            GameManager.Instance.SetMinionTargeting(false);
            RemovePlayPreview();
            GameManager.Instance.cursor = null;
            GameManager.Instance.ClearHighlights();
            transform.localPosition = Vector3.zero;
        }

        private void RemovePlayPreview()
        {
            if (playPreview == null) return;

            playPreview.transform.SetParent(null);
            Destroy(playPreview.gameObject);
            playPreview = null;
        }
        public void OnMouseEnter()
        {
            GameManager game = GameManager.Instance;
            if (game == null) return;
            if (IsInLocalHand) game.hoveredHandCard = this;
            if (Hidden || game.cursor != null || game.IsAnimatingCardDraw(this)) return;
            transform.localScale = standardScale * 1.2f;
            HighlightCard();
        }
        public void HighlightCard()
        {
            if (Hidden) return;
            GameManager.Instance.CardHighlighter?.Show(this);
        }
        public void SetVisualFrom(Card source)
        {
            sr.sprite = source.cardBack;
            if (cardArt != null) cardArt.sprite = source.ArtSprite;
            if (CardFrame != null && source.CardFrame != null) CardFrame.color = source.CardFrame.color;
            ApplyFrame(source.cardType, CardFrame, attackSymbol, healthSymbol);
            if (textBox != null && source.textBox != null) textBox.color = source.textBox.color;
            if (classImage != null)
            {
                classImage.sprite = source.ClassSprite;
                classImage.enabled = source.ClassSprite != null;
            }
            source.UpdateManaCost();
            CopyLabel(manaCostLabel, source.manaCostLabel);
            CopyLabel(cardNameLabel, source.cardNameLabel);
            CopyLabel(attackLabel, source.attackLabel);
            CopyLabel(healthLabel, source.healthLabel);
            CopyLabel(cardTagsLabel, source.cardTagsLabel);
            CopyLabel(effectLabel, source.effectLabel);
            foreach (Transform child in transform)
                child.gameObject.SetActive(true);
            if (playableOutline != null) playableOutline.enabled = false;
        }
        private static void CopyLabel(TextMeshProUGUI destination, TextMeshProUGUI source)
        {
            if (destination == null || source == null) return;
            destination.text = source.text;
            destination.color = source.color;
        }
        internal static void ApplyFrame(CardType type, Image frame, Image attack, Image health)
        {
            bool isMinion = type == CardType.Minion;
            if (frame != null)
            {
                if (isMinion)
                    frame.sprite = minionFrameSprite ??= Resources.Load<Sprite>("Grafika/Standard-Frame");
                else
                    frame.sprite = nonMinionFrameSprite ??= Resources.Load<Sprite>("Grafika/Standard-spell-Frame");
            }
            if (attack != null) attack.enabled = isMinion;
            if (health != null) health.enabled = isMinion;
        }
        private static Sprite LoadClassSprite(string cardClass)
        {
            if (string.IsNullOrEmpty(cardClass) || cardClass == "Neutral") return null;
            if (classSpriteCache.TryGetValue(cardClass, out Sprite sprite)) return sprite;
            sprite = Resources.Load<Sprite>($"Grafika/{cardClass}");
            classSpriteCache[cardClass] = sprite;
            if (sprite == null) Debug.LogWarning($"Missing class image: Assets/Resources/Grafika/{cardClass}.png");
            return sprite;
        }
        public void OnMouseExit()
        {
            transform.localScale = standardScale;//we cleanup regardless just in case
            GameManager game = GameManager.Instance;
            if (game == null) return;
            if (game.hoveredHandCard == this) game.hoveredHandCard = null;
            DeHighlightCard();
        }
        public void DeHighlightCard()
        {
            GameManager.Instance.CardHighlighter?.Hide(this);
        }

        internal Minion PlayMinion(CardSlot slot, GameActor target, int[] choices = null)
        {
            OnSelfPlayed?.Invoke(this, new(CardType.Minion, target, choices));
            Minion m = CreateMinionVisual(slot, playSound: true);
            foreach (Type script in scriptTypes)
            {
                m.gameObject.AddComponent(script);
            }
            m.Summoned(choices);//Selfsummon
            GameManager.Instance.InvokeSummoned(m);//TODO: probably do the InvokeSummoned on one place
            return m;
        }

        internal Minion SummonMinion(CardSlot slot)
        {
            Minion minion = CreateMinionVisual(slot, playSound: true);
            foreach (Type script in scriptTypes)
            {
                minion.gameObject.AddComponent(script);
            }
            minion.Summoned();
            GameManager.Instance.InvokeSummoned(minion);
            return minion;
        }

        private Minion CreateMinionVisual(CardSlot slot, bool playSound)
        {
            Minion m = CreateTableActor<Minion>(TableActorPrefab, slot, -90);
            m.Initialize(this);
            if (playSound && !GameManager.Instance.IsSimulation) m.audioSource.PlayOneShot(cardPlaced);
            return m;
        }


        /// <summary>
        /// 
        /// </summary>
        /// <param name="target">null if no target given</param>
        internal void CastSpell(GameActor target, int[] choices = null)
        {
            if (IsExperiment)
            {
                CardSlot slot = GameManager.Instance.GetFreeEffectSlot(Owner);
                if (slot == null) throw new InvalidOperationException("An Experiment was cast without a free Effect slot.");
                Effect effect = PlaceEffect(slot);
                effect.isExperiment = true;
            }
            else OnSelfPlayed?.Invoke(this, new(CardType.Spell, target, choices));
            if (!GameManager.Instance.IsSimulation) audioSource.PlayOneShot(cardPlaced);
        }
        public Effect PlaceEffect(CardSlot slot)
        {
            Effect e = CreateTableActor<Effect>(EffectPrefab, slot, 0);
            e.Initialize(this);
            foreach (Type script in scriptTypes)
            {
                e.gameObject.AddComponent(script);
            }
            return e;
        }

        internal Field PlayField(int[] choices = null)
        {
            OnSelfPlayed?.Invoke(this, new(CardType.Field, null, choices));
            Field f = CreateTableActor<Field>(TableActorPrefab, GameManager.Instance.FieldSlot, -90);
            f.Initialize(this);
            if (!GameManager.Instance.IsSimulation) f.audioSource.PlayOneShot(cardPlaced);
            foreach (Type script in scriptTypes)
            {
                f.gameObject.AddComponent(script);
            }
            GameManager.Instance.RefreshHandVisibility();
            return f;
        }

        private static T CreateTableActor<T>(GameObject prefab, CardSlot slot, int angle) where T : TableActor
        {
            GameManager game = GameManager.Instance;
            if (game.IsForecast) return game.CreateForecastPiece<T>(slot.transform);

            GameObject piece = Instantiate(prefab, slot.transform);
            piece.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.AngleAxis(angle, Vector3.forward));
            return piece.GetComponent<T>();
        }
    }
}
