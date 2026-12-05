using System;
using System.Collections.Generic;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;

namespace MorakMorak.Tests.EditMode
{
    internal sealed class ProductDomainTestData : IDisposable
    {
        internal readonly ProductCompositionTestData Inputs = new ProductCompositionTestData();
        internal readonly PrototypeProductComposition Product;
        private long _sequence;

        internal ProductDomainTestData(int initialKind = -1, int quantity = 1, string production = null, string off = null,
            string basePrice = null, string ratio = null, string period = null)
        {
            if (off != null) { Inputs.FlagOff(off); }
            if (initialKind >= 0 || production != null || basePrice != null || ratio != null || period != null)
            {
                var input = (Dictionary<string, object>)Inputs.Supply.Codec.Parse(Inputs.Policy.Document.Text).Value;
                var row = PrototypePolicyTestData.Automation(input, initialKind < 0 ? 0 : initialKind);
                if (initialKind >= 0) { row["initialCount"] = quantity.ToString(System.Globalization.CultureInfo.InvariantCulture); }
                if (production != null) { row["production"] = production; }
                if (basePrice != null) { row["basePrice"] = basePrice; }
                if (ratio != null) { row["growthRatio"] = ratio; }
                if (period != null) { row["periodSeconds"] = period; }
                var policy = PrototypePolicyTestData.Valid(input);
                Inputs.Policy.Document = Inputs.Supply.Document(GameplayModelTestData.Valid(Inputs.Supply.Codec.Encode(policy)));
            }
            Product = GameplayModelTestData.Valid(Inputs.Initialize());
        }

        internal SessionReadSnapshot Current { get { return Product.Binding.Current; } }
        internal GameSessionResult TapAt(long milliseconds)
        {
            Inputs.Clock.Counter = milliseconds;
            return ProductCompositionTestData.Tap(Product, _sequence++);
        }
        internal GameSessionResult Buy(string id = "automation-0001")
        {
            return ProductCompositionTestData.Buy(Product, _sequence++, id);
        }
        internal GameSessionResult TickAt(long milliseconds)
        {
            Inputs.Clock.Counter = milliseconds;
            return Product.Binding.Tick();
        }
        internal GameplayQuerySnapshot Read() { return GameplayModelTestData.Valid(Product.ReadGameplay()); }
        public void Dispose() { Inputs.Controller.Dispose(); }
    }
}
