using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame
{
    [RequireComponent(typeof(Image))]
    public abstract class PlacableSlot : CardSlot
    {
        public abstract bool IsCardPlacable(Card c);
        Image HighlightBox;
        Color highlightc = new(0, 1, 0, 0.3f);

        public /*override*/ void Awake()
        {
            HighlightBox = GetComponent<Image>();
        }
        protected virtual void OnMouseOver()
        {
            if (GameManager.Instance.cursor != null && GameManager.Instance.cursor is Card holding && IsCardPlacable(holding))
            {
                if (holding.cardType == Card.CardType.Field || (holding.cardType == Card.CardType.Minion && transform.childCount == 0))
                {
                    HighlightBox.color = highlightc;
                    GameManager.Instance.highlightedSlot = transform;
                }
            }
        }
        protected virtual void OnMouseExit()
        {
            if (Owner != GameManager.P.P1) return;
            HighlightBox.color = new(0, 0, 0, 0);
            if (GameManager.Instance.highlightedSlot == transform)
                GameManager.Instance.highlightedSlot = null;
        }
    }

    public class CardSlot : MonoBehaviour
    {
        public bool Occupied { get => transform.childCount != 0; }
        public GameManager.P Owner { get; set; }
        AudioSource minionDestroyPlayer;
        public int index;
        public virtual void Start()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsSimulation) return;
            minionDestroyPlayer = gameObject.AddComponent<AudioSource>();
            minionDestroyPlayer.clip = Resources.Load<AudioClip>("Sounds/MinionDestroyed");
        }
        public void Initialize(GameManager.P owner, int index)
        {
            Owner = owner;
            this.index = index;
        }
        public void PlaceCard(Card c)
        {
            if (Occupied) throw new CardSlotException("Already occupied");
            c.transform.SetParent(transform, false);
        }
        public Card GetCard() => transform.GetComponentInChildren<Card>();
        public Card PopCard()
        {
            Card c = transform.GetComponentInChildren<Card>(includeInactive: true);
            c.backupOwner = Owner;
            c.transform.localScale = c.standardScale;
            c.transform.SetParent(null, false);
            return c;
        }
        public Minion GetMinion() => transform.GetComponentInChildren<Minion>();
        public void RemoveMinion(Minion minion)
        {
            RemoveActor(minion);
            if (minionDestroyPlayer != null) minionDestroyPlayer.Play();
        }
        public void RemoveActor(TableActor actor = null)
        {
            actor = actor != null ? actor : transform.GetComponentInChildren<TableActor>();
            if (actor!=null){
                actor.transform.SetParent(null);
                GameManager.DestroyGamePiece(actor.gameObject);
                Card card = PopCard();
                card.gameObject.SetActive(true);
                GameManager.Instance.AddToGrave(card, card.Owner);
            }
        }
        public class CardSlotException : Exception
        {
            public CardSlotException(string message) : base(message) { }
        }
    }
}
