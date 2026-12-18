using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace CardGame
{
    public class Grave : MonoBehaviour, IList<Card>, IPointerClickHandler
    {
        CardPile pile = new();
        [SerializeField] private Sprite graveSprite;

#if UNITY_EDITOR
        private void OnValidate()
        {
            Sprite imported = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(
                "Assets/CardArt/CardFaces/grave.png");
            if (imported != null) graveSprite = imported;
        }
#endif

        private void Awake()
        {
            // Test graves can be ordinary GameObjects; the game scene graves are UI elements.
            if (!TryGetComponent<RectTransform>(out _)) return;
            Image image = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
            image.sprite = graveSprite;
            image.preserveAspect = true;
            image.raycastTarget = true;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                GravePreviewUI.Show(this);
        }


        public Card this[int index] { get => pile.Cards[index]; set => throw new System.NotImplementedException(); }

        public int Count => pile.Cards.Count;

        public bool IsReadOnly => false;

        public void Add(Card item)
        {
            if (item == null) throw new System.ArgumentNullException(nameof(item));

            PlaceInGrave(item);
            pile.Cards.Add(item);
            pile.NotifyChanged();
        }

        private void PlaceInGrave(Card item)
        {
            item.transform.SetParent(transform, false);
            item.transform.localPosition = Vector3.zero;
            item.Hidden = true;
            item.GetComponent<Image>().enabled = false;
            if (item.TryGetComponent(out Collider2D collider)) collider.enabled = false;
        }
        /// <summary>
        /// Destroys all Cards in grave
        /// </summary>
        public void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
                GameManager.DestroyGamePiece(transform.GetChild(i).gameObject);
            pile.Cards.Clear();
            pile.NotifyChanged();
        }

        public bool Contains(Card item) => pile.Cards.Contains(item);

        public void CopyTo(Card[] array, int arrayIndex)
        {
            pile.Cards.CopyTo(array, arrayIndex);
        }

        public IEnumerator<Card> GetEnumerator() => pile.Cards.GetEnumerator();

        public int IndexOf(Card item) => pile.Cards.IndexOf(item);

        public void Insert(int index, Card item)
        {
            if (item == null) throw new System.ArgumentNullException(nameof(item));
            if ((uint)index > (uint)pile.Cards.Count)
                throw new System.ArgumentOutOfRangeException(nameof(index));

            PlaceInGrave(item);
            pile.Cards.Insert(index, item);
            pile.NotifyChanged();
        }

        public bool Remove(Card item)
        {
            if (pile.Cards.Remove(item))
            {
                GameManager.DestroyGamePiece(item.gameObject);
                pile.NotifyChanged();
                return true;
            }
            return false;
        }

        /// <summary>
        /// Removes a card from the grave without destroying it, so it can be moved
        /// to another zone.
        /// </summary>
        public bool Take(Card item)
        {
            if (!pile.Cards.Remove(item)) return false;

            item.transform.SetParent(null, false);
            item.GetComponent<Image>().enabled = true;
            item.Hidden = false;
            if (item.TryGetComponent(out Collider2D collider)) collider.enabled = true;
            pile.NotifyChanged();
            return true;
        }

        public void RemoveAt(int index)
        {
            Card item = pile.Cards[index];
            pile.Cards.RemoveAt(index);
            GameManager.DestroyGamePiece(item.gameObject);
            pile.NotifyChanged();
        }

        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();

        public CardPile Pile => pile;

        public void UsePile(CardPile sharedPile)
        {
            pile = sharedPile ?? throw new System.ArgumentNullException(nameof(sharedPile));
        }
    }
}
