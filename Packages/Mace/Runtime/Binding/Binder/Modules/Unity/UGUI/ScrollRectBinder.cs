using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using UnityEngine.UI;
using Mace.Utils;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Mace
{
    [RequireComponent(typeof(ScrollRect))]
    [DefaultExecutionOrder(999)]
    public class ScrollRectBinder : ComponentBinder, IPointerDownHandler, IInitializePotentialDragHandler, IBeginDragHandler, IScrollHandler
    {
        private const float FocusAnimationStopDistance = 0.5f;

        [SerializeField] private BindingInfo focusItem = BindingInfo.Variable<object>();
        [SerializeField] private Vector2 focusMargin;
        [SerializeField] private Vector2 focusPointOffset;
        [SerializeField] private NothingSelectedBehaviorMode nothingSelectedBehaviorMode;
        [SerializeField] private FocusScrollAnimationPlaybackMode focusScrollAnimationPlaybackMode;
        [SerializeField, Min(0f)] private float focusScrollSpeed;
        private ScrollRect scrollRect;
        private RectTransform focusedChild;
        private Vector2 focusAnimationTargetPosition;
        private Vector2 lastProgrammaticPosition;
        private bool isBindingInitialNotification;
        private bool isFocusAnimationPlaying;
        private bool isRefocusPending;
        private bool hasProgrammaticPositionChange;

        private enum NothingSelectedBehaviorMode : byte
        {
            ResetScroll = 0,
            KeepCurrent = 1,
        }

        private enum FocusScrollAnimationPlaybackMode : byte
        {
            AnimateOnEnableAndTargetChange = 0,
            AnimateOnTargetChangeOnly = 1,
        }

        protected override void Awake()
        {
            base.Awake();
            scrollRect = GetComponent<ScrollRect>();
            RegisterVariable<object>(focusItem).OnChanged(OnItemChanged);
        }

        protected override void OnEnable()
        {
            isBindingInitialNotification = true;
            base.OnEnable();
            isBindingInitialNotification = false;
            scrollRect.onValueChanged.AddListener(OnScrollRectValueChanged);
        }

        protected override void OnDisable()
        {
            ReleaseFocus();
            scrollRect.onValueChanged.RemoveListener(OnScrollRectValueChanged);
            base.OnDisable();
        }

        private void Update()
        {
            if (!isFocusAnimationPlaying)
            {
                return;
            }

            Vector2 currentPosition = scrollRect.content.anchoredPosition;
            float step = 1f - Mathf.Exp(-focusScrollSpeed * Time.deltaTime);
            Vector2 newPosition = Vector2.Lerp(currentPosition, focusAnimationTargetPosition, step);

            if ((newPosition - focusAnimationTargetPosition).sqrMagnitude <= FocusAnimationStopDistance * FocusAnimationStopDistance)
            {
                newPosition = focusAnimationTargetPosition;
                isFocusAnimationPlaying = false;
            }

            SetContentPosition(newPosition);
        }

        // Runs after the scroll rect's own LateUpdate, so a reapplied focus also stops its elastic return.
        private void LateUpdate()
        {
            if (!isRefocusPending)
            {
                return;
            }

            isRefocusPending = false;
            if (focusedChild == null || focusedChild.parent != scrollRect.content)
            {
                focusedChild = null;
                return;
            }

            Vector2 targetPosition = scrollRect.GetFocusOnChildContentPosition(focusedChild, focusMargin, focusPointOffset);
            if (isFocusAnimationPlaying)
            {
                focusAnimationTargetPosition = targetPosition;
                return;
            }

            scrollRect.StopMovement();
            SetContentPosition(targetPosition);
        }

        // The view can keep resizing after a focus, for example during an opening animation, so the focus is reapplied
        // until the player scrolls.
        private void OnRectTransformDimensionsChange()
        {
            if (focusedChild != null)
            {
                isRefocusPending = true;
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            ReleaseFocus();
        }

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            ReleaseFocus();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            ReleaseFocus();
        }

        public void OnScroll(PointerEventData eventData)
        {
            ReleaseFocus();
        }

        private void OnItemChanged(object itemViewModel)
        {
            if (!TryFocusOnItem(itemViewModel))
            {
                focusedChild = null;
                ResetScrollIfNeeded();
            }
        }

        private bool TryFocusOnItem(object itemViewModel)
        {
            if (itemViewModel == null)
            {
                return false;
            }

            RectTransform parentTransform = scrollRect.content;
            int childCount = parentTransform.childCount;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = parentTransform.GetChild(i);
                ViewModelComponent viewModelComponent = child.GetComponent<ViewModelComponent>();
                if (viewModelComponent != null && viewModelComponent.ViewModel == itemViewModel)
                {
                    FocusOnChild(child as RectTransform);
                    return true;
                }
            }

            return false;
        }

        private void FocusOnChild(RectTransform child)
        {
            if (child == null)
            {
                return;
            }

            focusedChild = child;
            scrollRect.StopMovement();
            Vector2 targetPosition = scrollRect.GetFocusOnChildContentPosition(child, focusMargin, focusPointOffset);
            if (!ShouldAnimateFocus())
            {
                CancelFocusAnimation();
                SetContentPosition(targetPosition);
                return;
            }

            focusAnimationTargetPosition = targetPosition;
            isFocusAnimationPlaying = true;
        }

        private void ResetScrollIfNeeded()
        {
            CancelFocusAnimation();
            switch (nothingSelectedBehaviorMode)
            {
                case NothingSelectedBehaviorMode.ResetScroll:
                    SetContentPosition(Vector2.zero);
                    break;
                case NothingSelectedBehaviorMode.KeepCurrent:
                default:
                    // Do nothing
                    break;
            }
        }

        private void OnScrollRectValueChanged(Vector2 value)
        {
            if (hasProgrammaticPositionChange)
            {
                hasProgrammaticPositionChange = false;
                if ((scrollRect.content.anchoredPosition - lastProgrammaticPosition).sqrMagnitude <= 0.01f)
                {
                    return;
                }
            }

            if (isFocusAnimationPlaying)
            {
                CancelFocusAnimation();
            }
        }

        private bool ShouldAnimateFocus()
        {
            if (focusScrollSpeed <= 0f)
            {
                return false;
            }

            return !isBindingInitialNotification ||
                   focusScrollAnimationPlaybackMode == FocusScrollAnimationPlaybackMode.AnimateOnEnableAndTargetChange;
        }

        private void CancelFocusAnimation()
        {
            if (!isFocusAnimationPlaying)
            {
                return;
            }

            isFocusAnimationPlaying = false;
            scrollRect.StopMovement();
        }

        // The player owns the scroll position from now on, so resizes no longer refocus.
        private void ReleaseFocus()
        {
            focusedChild = null;
            isRefocusPending = false;
            CancelFocusAnimation();
        }

        private void SetContentPosition(Vector2 position)
        {
            lastProgrammaticPosition = position;
            hasProgrammaticPositionChange = true;
            scrollRect.content.anchoredPosition = position;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            ScrollRect targetScrollRect = scrollRect != null ? scrollRect : GetComponent<ScrollRect>();
            if (targetScrollRect == null || targetScrollRect.viewport == null)
            {
                return;
            }

            Rect focusZone = targetScrollRect.GetFocusZone(focusMargin, focusPointOffset);
            Vector3 bottomLeft = new Vector3(focusZone.xMin, focusZone.yMin, 0f);
            Vector3 topLeft = new Vector3(focusZone.xMin, focusZone.yMax, 0f);
            Vector3 topRight = new Vector3(focusZone.xMax, focusZone.yMax, 0f);
            Vector3 bottomRight = new Vector3(focusZone.xMax, focusZone.yMin, 0f);

            Color color = Gizmos.color;
            Matrix4x4 matrix = Gizmos.matrix;

            Gizmos.color = Color.white;
            Gizmos.matrix = targetScrollRect.viewport.localToWorldMatrix;
            Gizmos.DrawLine(bottomLeft, topLeft);
            Gizmos.DrawLine(topLeft, topRight);
            Gizmos.DrawLine(topRight, bottomRight);
            Gizmos.DrawLine(bottomRight, bottomLeft);
            DrawFocusPointGizmo(focusZone.center, targetScrollRect.viewport.rect);

            Gizmos.matrix = matrix;
            Gizmos.color = color;
        }

        private static void DrawFocusPointGizmo(Vector2 center, Rect viewportRect)
        {
            float size = Mathf.Max(5f, Mathf.Min(viewportRect.width, viewportRect.height) * 0.03f);
            Vector3 left = new Vector3(center.x - size, center.y, 0f);
            Vector3 right = new Vector3(center.x + size, center.y, 0f);
            Vector3 bottom = new Vector3(center.x, center.y - size, 0f);
            Vector3 top = new Vector3(center.x, center.y + size, 0f);

            Gizmos.DrawLine(left, right);
            Gizmos.DrawLine(bottom, top);
        }

        [MenuItem("CONTEXT/ScrollRect/Add Binder")]
        private static void AddBinder(MenuCommand command)
        {
            ScrollRect context = (ScrollRect)command.context;
            context.GetOrAddComponent<ScrollRectBinder>();
        }
#endif
    }
}