using Mace.Utils;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Mace
{
    [RequireComponent(typeof(Image))]
    public class ImageBinder : GraphicBinder
    {
        [SerializeField] private BindingInfo sourceImage = BindingInfo.Variable<Sprite>();
        [SerializeField] private BindingInfo fillAmount = BindingInfo.Variable<float>();
        [SerializeField] private bool useImageNativeSize;

        private Image imageComponent;
        private Sprite defaultSprite;

        protected override void Awake()
        {
            base.Awake();
            imageComponent = GetComponent<Image>();
            defaultSprite = imageComponent.sprite;
            RegisterVariable<Sprite>(sourceImage).OnChanged(HandleSourceImageChange);
            RegisterVariable<float>(fillAmount).OnChanged(HandleFillAmountChange);
        }

        private void HandleFillAmountChange(float newValue)
        {
            imageComponent.fillAmount = newValue;
        }

        private void HandleSourceImageChange(Sprite newValue)
        {
            // A missing value restores the authored sprite.
            imageComponent.sprite = newValue != null ? newValue : defaultSprite;
            if (useImageNativeSize)
            {
                imageComponent.SetNativeSize();
            }
        }
        
#if UNITY_EDITOR
        [MenuItem("CONTEXT/Image/Add Binder")]
        private static void AddBinder(MenuCommand command)
        {
            Image context = (Image)command.context;
            context.GetOrAddComponent<ImageBinder>();
        }
#endif
    }
}
