using System;
using Mace.Utils;
using UnityEngine;

namespace Mace
{
    public abstract class Binding : IBinding
    {
        public abstract bool IsBound { get; }

        protected readonly BindingInfo bindingInfo;
        protected readonly Component viewModel;

        private ViewModelComponent observedContainer;
        private bool hasProperty;

        public Binding(BindingInfo bindingInfo, Component viewModel)
        {
            this.bindingInfo = bindingInfo;
            this.viewModel = viewModel;
        }

        public void Bind()
        {
            if (bindingInfo is ConstantBindingInfo constant && constant.UseConstant)
            {
                BindConstant(bindingInfo);
            }
            else
            {
                BindProperty();
            }
        }

        public void Unbind()
        {
            StopObservingContainer();
            hasProperty = false;
            UnbindProperty();
        }

        protected abstract Type GetBindingType();

        protected abstract void BindProperty(object property);

        protected abstract void UnbindProperty();

        // Unsubscribes from the property and leaves the exposed value as it is.
        protected virtual void ReleaseProperty()
        {
            UnbindProperty();
        }

        protected virtual void BindConstant(BindingInfo info)
        {
        }

        protected static string GetViewModelPath(Component context)
        {
            return $"{context.transform.PathToString()}@{context.GetType().Name}";
        }

        private void BindProperty()
        {
            StopObservingContainer();
            object property = FindProperty();

            if (property != null)
            {
                // Still bound when the value being bound switches on the object of this binding, which binds again from its
                // OnEnable. The listeners do not hear that the value is gone: one that hides the object on Cleared would
                // switch it off and on without end.
                if (hasProperty)
                {
                    ReleaseProperty();
                }

                hasProperty = true;
                BindProperty(property);
            }
            else if (hasProperty)
            {
                hasProperty = false;
                UnbindProperty();
            }

            ObserveContainer();
        }

        private object FindProperty()
        {
            if (HasToBeDynamicallyBound())
            {
                bindingInfo.ViewModelContainer = ViewModelComponentTree.FindBindableComponent(bindingInfo.Path, GetBindingType(), viewModel.transform);
            }

            if (!bindingInfo.ViewModelContainer || bindingInfo.ViewModelContainer.ViewModel == null)
            {
                return null;
            }

            object property = ViewModelComponentTree.Bind(bindingInfo.Path, bindingInfo.ViewModelContainer);

            if (property == null)
            {
                Debug.LogError($"Property \"{bindingInfo.Path}\" not found in {bindingInfo.ViewModelContainer.ViewModel.GetType()} class.", viewModel);
            }

            return property;
        }

        private void ObserveContainer()
        {
            if (ReferenceEquals(observedContainer, null) && bindingInfo.ViewModelContainer)
            {
                observedContainer = bindingInfo.ViewModelContainer;
                observedContainer.ViewModelChanged += OnViewModelChanged;
            }
        }

        private void StopObservingContainer()
        {
            if (!ReferenceEquals(observedContainer, null))
            {
                observedContainer.ViewModelChanged -= OnViewModelChanged;
                observedContainer = null;
            }
        }

        private bool HasToBeDynamicallyBound()
        {
            return (bindingInfo.ForceDynamicBinding || !bindingInfo.ViewModelContainer) && !string.IsNullOrEmpty(bindingInfo.Path);
        }

        private void OnViewModelChanged(object sender, IViewModel lastViewModel, IViewModel newViewModel)
        {
            // Unsubscribing does not stop an event that is already being raised: a listener before this one may have
            // switched off the object of this binding, and with it the binding.
            if (!ReferenceEquals(sender, observedContainer))
            {
                return;
            }

            Unbind();

            // Operators release nothing when they are destroyed, so the owner may be gone by now.
            if (viewModel)
            {
                Bind();
            }
        }
    }
}