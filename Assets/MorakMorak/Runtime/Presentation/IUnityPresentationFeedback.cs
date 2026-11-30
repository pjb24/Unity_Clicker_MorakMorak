using System;

namespace MorakMorak.Presentation
{
    public interface IUnityPresentationFeedback : IDisposable
    {
        bool IsValid
        {
            get;
        }

        void Play();
    }
}
