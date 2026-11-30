using System;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Presentation
{
    // Caller supplies a dedicated source. This adapter never creates/searches Scene objects.
    public sealed class AudioSourcePresentationFeedback : IUnityPresentationFeedbackFactory, IDisposable
    {
        private readonly AudioSource _source;
        private Lease _playing;
        private bool _disposed;
        public AudioSourcePresentationFeedback(AudioSource source)
        {
            _source = source;
        }

        public FeatureValidationResult<IUnityPresentationFeedback> Prepare(AudioClip clip)
        {
            if (_disposed || _source == null || clip == null)
            {
                return FeatureValidationResult<IUnityPresentationFeedback>.Failure(new FeatureDiagnostic("InvalidPresentationAudio", "feedback"));
            }

            return FeatureValidationResult<IUnityPresentationFeedback>.Success(new Lease(this, clip));
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_playing != null)
            {
                _playing.Dispose();
            }
        }

        private sealed class Lease : IUnityPresentationFeedback
        {
            private readonly AudioSourcePresentationFeedback _owner;
            private AudioClip _clip;
            private bool _disposed;
            internal Lease(AudioSourcePresentationFeedback owner, AudioClip clip)
            {
                _owner = owner;
                _clip = clip;
            }

            public bool IsValid
            {
                get
                {
                    return !_disposed && !_owner._disposed && _owner._source != null && _clip != null;
                }
            }

            public void Play()
            {
                if (!IsValid || !_owner._source.isActiveAndEnabled)
                {
                    throw new InvalidOperationException("InvalidPresentationAudio");
                }

                _owner._source.Stop();
                _owner._source.PlayOneShot(_clip);
                _owner._playing = this;
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                if (ReferenceEquals(_owner._playing, this))
                {
                    if (_owner._source != null)
                    {
                        _owner._source.Stop();
                    }

                    _owner._playing = null;
                }

                _clip = null;
            }
        }
    }
}
