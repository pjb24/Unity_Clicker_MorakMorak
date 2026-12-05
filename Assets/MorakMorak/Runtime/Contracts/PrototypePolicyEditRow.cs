namespace MorakMorak.Contracts
{
    public sealed class PrototypePolicyEditRow
    {
        public string Id { get; }
        public string Name { get; }
        public string BasePrice { get; }
        public string GrowthRatio { get; }
        public string Production { get; }
        public string PeriodSeconds { get; }

        public PrototypePolicyEditRow(string id, string name, string price, string ratio, string production, string period)
        {
            Id = id;
            Name = name;
            BasePrice = price;
            GrowthRatio = ratio;
            Production = production;
            PeriodSeconds = period;
        }
    }
}
