using System;
using UnityEngine;

namespace CardGame
{

    public class Effect : TableActor
    {
        public bool isExperiment = false;
        public int CardID { get; private set; }
        public string CardName { get; private set; }//TODO: Unneeded or to be placed into TableActor

        public override void OnMouseEnter()
        {
            if (GameManager.Instance.cursor == null && Original != null)
                GameManager.Instance.CardHighlighter?.Show(Original);
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null && Original != null)
                GameManager.Instance.CardHighlighter?.Hide(Original);
        }

        public void Destroy()
        {
            CardSlot slot = GetComponentInParent<CardSlot>();
            if (slot != null) backupOwner = slot.Owner;
            transform.SetParent(null);
            GameManager.DestroyGamePiece(gameObject);
        }
        public override void Initialize(Card c)
        {
            base.Initialize(c);
            CardID = c.ID;
            CardName = c.cardname;
            isExperiment = c.IsExperiment;
            if (graphic != null && isExperiment && Owner==GameManager.P.P2) {
                graphic.sprite = c.cardBack;
            }
        }
    }
}
