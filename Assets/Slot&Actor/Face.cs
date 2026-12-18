using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CardGame
{
    public class Face : DamageableActor//We may wanna do some class Targettable or something. Its too similar to Minions and yet I don't want to do deeper inheritance from TableActors Well look at what I did. I did deeper inheritance yipeee
    {
        public override GameManager.P Owner
        {
            get {
                return GetComponentInParent<HPCounter>().Owner;
            }
        }
        public override void Initialize(Card c)
        {
            //base.Initialize(c); don't. This does nothing until we figure our Hero cards. WHICH WE ARE NOT DOING NOW
        }
        internal override void Awake()
        {
            base.Awake();
            if (HighlightRim == null) return;
            defaultColor = HighlightRim.color;
            highlightColor = new(defaultColor.r, defaultColor.g, defaultColor.b, 0.8f);
            attkColor = new(defaultColor.g, defaultColor.r, defaultColor.b, 0.8f);
        }
        public override void OnMouseEnter()
        {
            if (GameManager.Instance.cursor == null) return;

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
        public override void OnMouseExit()
        {
            HighlightRim.color = defaultColor;
            if (GameManager.Instance.highlightedActor == this)
                GameManager.Instance.highlightedActor = null;
        }

        public override void Damage(int ammount)
        {
            if (Immune) return;
            GetComponentInParent<HPCounter>().Health-= ammount;
        }

        public override void Heal(int ammount)
        {
            GetComponentInParent<HPCounter>().Heal(ammount);
        }
    }
}
