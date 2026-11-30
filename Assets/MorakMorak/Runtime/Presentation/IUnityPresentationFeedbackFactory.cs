using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Presentation
{
    public interface IUnityPresentationFeedbackFactory
    {
        FeatureValidationResult<IUnityPresentationFeedback> Prepare(AudioClip clip);
    }
}
