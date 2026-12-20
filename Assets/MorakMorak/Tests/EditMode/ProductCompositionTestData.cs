using System;
using System.IO;
using MorakMorak.Application;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;

namespace MorakMorak.Tests.EditMode
{
    internal sealed class ProductCompositionTestData
    {
        internal readonly PrototypeSupplyTestData Supply = new PrototypeSupplyTestData();
        internal readonly LifecycleTestData.Clock Clock = new LifecycleTestData.Clock();
        internal readonly Host Target = new Host();
        internal readonly PrototypeSupplyTestData.Source Policy;
        internal readonly string Profile = Read("Assets/MorakMorak/Policies/IdentifierProfile.json");
        internal readonly string Graph = Read("Assets/MorakMorak/Configuration/FeatureDependencies.json");
        internal string Registry = Read("Assets/MorakMorak/Policies/ProductGameRegistry.json");
        internal string Configuration = Read("Assets/MorakMorak/Configuration/PrototypeGame.json");
        internal readonly PrototypeProductController Controller;
        internal PrototypeProductPolicies.Inputs ProgressPolicies = ReadProgressPolicies();
        internal string SlotId = "slot-0001";
        internal IStoragePort ProgressStorage;

        internal ProductCompositionTestData(ProgressSaveAdmission admission = null, Action<Action> dispatchSave = null,
            Action<Action> deliverSave = null, ISessionBindingHost bindingHost = null)
        {
            Policy = new PrototypeSupplyTestData.Source { Document = Supply.Document(Read("Assets/MorakMorak/Policies/PrototypePolicy.json")) };
            Controller = new PrototypeProductController(bindingHost ?? Target, admission, dispatchSave, deliverSave);
        }
        internal FeatureValidationResult<PrototypeProductComposition> Initialize(IClockSource clock = null)
        {
            return Controller.InitializeSession(Profile, Graph, Registry, Configuration, Policy, clock ?? Clock, ProgressPolicies, SlotId, ProgressStorage);
        }
        internal void FlagOff(string id)
        {
            Configuration = Configuration.Replace("\"id\":\"" + id + "\",\"requested\":true", "\"id\":\"" + id + "\",\"requested\":false");
        }
        internal static string Read(string path) { return File.ReadAllText(Path.Combine(PrototypeSupplyTestData.Project, path)); }
        internal static byte[] ReadProgressPolicy(string name) => File.ReadAllBytes(Path.Combine(PrototypeSupplyTestData.Project,
            "Assets/MorakMorak/Resources/ProgressPolicies", name + ".json"));

        internal static PrototypeProductPolicies.Inputs ReadProgressPolicies() => new PrototypeProductPolicies.Inputs(
            ReadProgressPolicy("SAVE_POLICY"), ReadProgressPolicy("OFFLINE_POLICY"), ReadProgressPolicy("NUMERIC_POLICY"), ReadProgressPolicy("TIME_POLICY"));
        internal static GameSessionResult Tap(PrototypeProductComposition product, long sequence)
        {
            var token = GameplayModelTestData.Valid(product.Binding.CaptureInput());
            return product.Binding.Tap(token, product.Binding.Current.Gameplay.State.Stamp, sequence);
        }
        internal static GameSessionResult Buy(PrototypeProductComposition product, long sequence, string id = "automation-0001")
        {
            var token = GameplayModelTestData.Valid(product.Binding.CaptureInput());
            return product.Binding.Purchase(token, product.Binding.Current.Gameplay.State.Stamp, sequence, id, ExactValue.One);
        }
        internal sealed class Host : ISessionBindingHost
        {
            internal SessionLifecycleBinding Current;
            internal SessionLifecycleBinding Candidate;
            internal string Failure;
            internal bool Throw;
            internal int Calls;
            internal Action OnAttach;
            public FeatureValidationResult<SessionLifecycleBinding> Attach(SessionLifecycleBinding binding, bool replaceExisting = false)
            {
                Calls++; Candidate = binding;
                if (OnAttach != null) { OnAttach(); }
                if (Throw) { throw new InvalidOperationException(); }
                if (Failure != null) { return FeatureValidationResult<SessionLifecycleBinding>.Failure(new FeatureDiagnostic(Failure, "fake.host")); }
                if (Current != null && Current.IsActive && Current.Lifecycle.State != "Closed" && !replaceExisting)
                {
                    return FeatureValidationResult<SessionLifecycleBinding>.Failure(new FeatureDiagnostic("SessionHostAlreadyBound", "fake.host"));
                }
                if (Current != null) { Current.Dispose(); }
                Current = binding;
                return FeatureValidationResult<SessionLifecycleBinding>.Success(binding);
            }
        }
    }
}
