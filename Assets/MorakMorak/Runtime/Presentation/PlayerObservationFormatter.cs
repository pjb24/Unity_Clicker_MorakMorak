using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using MorakMorak.Contracts;

namespace MorakMorak.Presentation
{
    // Specific five-part wire format. All parts are checked before returning any output to a sink.
    public static class PlayerObservationFormatter
    {
        public const string Prefix = "[MorakObservation]";
        public const int MaximumFieldBytes = 512, MaximumLineBytes = 2048, MaximumObservationBytes = 8192;
        public sealed class Packet
        {
            public string Status { get; }
            public IReadOnlyList<string> Lines { get; }
            internal Packet(string status, IEnumerable<string> lines)
            { Status = status; Lines = new List<string>(lines).AsReadOnly(); }
        }
        public static Packet Format(PlayerObservation observation, string captureId, string segmentId, string observationId, string executionId)
        {
            bool idsValid = Id(captureId) && Id(segmentId) && Id(observationId) && Id(executionId);
            string status = idsValid && observation != null ? observation.Status : "FormatFailed";
            try
            {
                if (status == "Valid")
                {
                    var root = observation.Current; var query = observation.View.Query;
                    if (query.Automations.Count != 3 || root.Gameplay.State.Automations.Count != 3
                        || root.Gameplay.Facts.Automations.Count != 3 || observation.View.Rows.Count != 3)
                    { throw new FrameFailure("Partial"); }
                    var lines = new List<string>();
                    var header = Envelope(captureId, segmentId, observationId, 1, 5, "Valid");
                    var stamp = root.Gameplay.State.Stamp; var configuration = stamp.Evaluation.Configuration;
                    header.Add("execution", executionId, "definition", stamp.DefinitionIdentity, "gameId", configuration.GameId,
                        "definitionSchema", configuration.DefinitionSchema, "contentRevision", configuration.ContentRevision,
                        "graphRevision", configuration.GraphRevision, "supportRevision", configuration.SupportRevision,
                        "policyRevision", configuration.PolicyRevision, "evaluationRevision", stamp.Evaluation.EvaluationRevision,
                        "revision", stamp.Revision, "presentationGeneration", observation.PresentationGeneration,
                        "activePlay", root.ActivePlay, "simulation", root.Simulation, "lastCompletedReceipt", root.LastCompletedReceipt,
                        "lifecycle", observation.Lifecycle.State, "inputGeneration", observation.Lifecycle.InputGeneration,
                        "timeFaulted", observation.Lifecycle.TimeFaulted, "boundaryDiagnostic", observation.Lifecycle.BoundaryDiagnostic,
                        "excludedWallDuration", observation.Lifecycle.ExcludedWallDuration, "pending", "NotExposed",
                        "focused", observation.Focused, "paused", observation.Paused, "inputBlocked", observation.View.InputBlocked);
                    lines.Add(header.Finish());
                    var totals = Envelope(captureId, segmentId, observationId, 2, 5, "Valid");
                    var facts = root.Gameplay.Facts; var view = observation.View; var input = view.LastResult;
                    totals.Add("balance", root.Gameplay.State.Balance, "tapCount", facts.TapCount, "tapAcquired", facts.TapAcquired,
                        "productionAcquired", facts.ProductionAcquired, "totalAcquired", facts.TotalAcquired, "purchaseSpent", facts.PurchaseSpent,
                        "definitionRate", Value(query.DefinitionProductionRate), "definitionRateError", Error(query.DefinitionProductionRate),
                        "allowedRate", Value(query.AllowedProductionRate), "allowedRateError", Error(query.AllowedProductionRate),
                        "uiBalance", view.Balance, "uiProduction", view.Production, "uiDiagnostic", view.Diagnostic,
                        "downCount", view.DownCount, "upCount", view.UpCount, "lastCompletedUpCount", view.LastCompletedUpCount, "lastPointerOutcome", view.LastPointerOutcome,
                        "inputCoverage", "LastOnly/IntermediateNotCaptured", "lastAction", view.LastAction,
                        "lastResult", view.UpCount == 0 ? "NoInput" : input == null ? "NoCommand" : !input.IsSuccessful ? "CommandFailed" : input.InputPublished ? "Published" : "NoInput",
                        "lastInputGeneration", view.LastInputGeneration, "lastPresentationGeneration", view.UpCount == 0 ? (long?)null : observation.PresentationGeneration,
                        "inputPublished", input == null ? (object)null : input.InputPublished, "inputError", input == null || input.Error == null ? null : input.Error.Code,
                        "entryRevision", input == null ? (long?)null : input.EntryRevision, "settlementRevision", input == null ? (long?)null : input.SettlementRevision,
                        "resultRevision", input == null || input.Current == null ? (long?)null : input.Current.Gameplay.State.Stamp.Revision,
                        "resultDefinition", input == null || input.Current == null ? null : input.Current.Gameplay.State.Stamp.DefinitionIdentity,
                        "resultEvaluationRevision", input == null || input.Current == null ? (int?)null : input.Current.Gameplay.State.Stamp.Evaluation.EvaluationRevision,
                        "resultRelation", input == null || input.Current == null ? "NotExposed" : stamp.Matches(input.Current.Gameplay.State.Stamp) ? "Current" : stamp.SameExecution(input.Current.Gameplay.State.Stamp) ? "OlderRevision" : "DifferentExecution");
                    var codes = new List<string>();
                    if (input != null)
                    {
                        foreach (var diagnostic in input.NotificationErrors)
                        { if (codes.Count >= MaximumLineBytes) { throw new FrameFailure("Oversize"); } codes.Add(diagnostic.Code); }
                    }
                    totals.Add("notificationErrors", codes);
                    for (int i = 0; i < view.Rows.Count; i++)
                    { var row = view.Rows[i]; totals.Add("uiId" + i, row.ContentId, "uiInfo" + i, row.Info, "uiCaption" + i, row.Caption, "uiEnabled" + i, row.Enabled); }
                    lines.Add(totals.Finish());
                    var ids = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < 3; i++)
                    {
                        var item = query.Automations[i]; var state = FindState(root, item.ContentId); var history = FindFacts(facts, item.ContentId);
                        if (!ids.Add(item.ContentId) || state == null || history == null || state.Groups.Count > 1
                            || state.Owned != item.Owned || state.PurchaseIndex != item.PurchaseIndex || !HasDisplay(view, item.ContentId))
                        { throw new FrameFailure("Partial"); }
                        var group = state.Groups.Count == 0 ? null : state.Groups[0];
                        if (group != null && group.AutomationId != item.ContentId) { throw new FrameFailure("Partial"); }
                        var row = Envelope(captureId, segmentId, observationId, i + 3, 5, "Valid");
                        row.Add("contentId", item.ContentId, "owned", item.Owned, "purchaseIndex", item.PurchaseIndex,
                            "price", Value(item.Price), "priceError", Error(item.Price), "production", item.Production, "period", item.Period,
                            "definitionRate", Value(item.ProductionRate), "rateError", Error(item.ProductionRate),
                            "purchaseAllowed", item.PurchaseAccess.IsAvailable, "productionAllowed", item.ProductionAccess.IsAvailable,
                            "groupStatus", group == null ? "NoGroup" : "Present", "groupQuantity", group == null ? (BigInteger?)null : group.Quantity,
                            "groupProgress", group == null ? null : group.Progress, "purchases", history.Purchases, "spent", history.Spent,
                            "produced", history.Produced, "completedUnitCycles", history.CompletedUnitCycles);
                        lines.Add(row.Finish());
                    }
                    int bytes = 0; foreach (string line in lines) { bytes += Encoding.UTF8.GetByteCount(line); }
                    if (bytes > MaximumObservationBytes) { throw new FrameFailure("Oversize"); }
                    return new Packet("Valid", lines);
                }
            }
            catch (FrameFailure error) { status = error.Message; }
            catch (Exception) { status = "FormatFailed"; }
            // Invalid external IDs cannot make the failure frame unbounded. No exact data is truncated.
            return new Packet(status, new[] { Envelope(idsValid ? captureId : null, idsValid ? segmentId : null,
                idsValid ? observationId : null, 1, 1, status).Finish() });
        }
        private static bool Id(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 64) { return false; }
            foreach (char ch in value) { if (!(ch >= 'a' && ch <= 'z' || ch >= 'A' && ch <= 'Z' || ch >= '0' && ch <= '9' || ch == '-' || ch == '_')) { return false; } }
            return true;
        }
        private static ExactValue Value(FeatureValidationResult<ExactValue> result) { return result.IsValid ? result.Value : null; }
        private static string Error(FeatureValidationResult<ExactValue> result) { return result.IsValid ? null : result.Error.Code; }
        private static AutomationState FindState(SessionReadSnapshot root, string id)
        { foreach (var item in root.Gameplay.State.Automations) { if (item.ContentId == id) { return item; } } return null; }
        private static AutomationFacts FindFacts(FactSnapshot root, string id)
        { foreach (var item in root.Automations) { if (item.ContentId == id) { return item; } } return null; }
        private static bool HasDisplay(PlayerObservation.Display view, string id)
        { int count = 0; foreach (var row in view.Rows) { if (row.ContentId == id) { count++; } } return count == 1; }
        private static Line Envelope(string capture, string segment, string observation, int part, int parts, string status)
        { var line = new Line(); line.Add("schemaVersion", new JsonNumber(1), "captureId", capture, "segmentId", segment, "observationId", observation, "part", new JsonNumber(part), "parts", new JsonNumber(parts), "status", status); return line; }
        private sealed class JsonNumber
        { internal readonly int Value; internal JsonNumber(int value) { Value = value; } }
        private sealed class FrameFailure : Exception { public FrameFailure(string status) : base(status) { } }
        private sealed class Line
        {
            private readonly StringBuilder _text = new StringBuilder(Prefix + "{");
            private bool _first = true;
            public void Add(params object[] pairs)
            {
                for (int i = 0; i < pairs.Length; i += 2)
                {
                    if (!_first) { _text.Append(','); } _first = false;
                    Quote((string)pairs[i]); _text.Append(':'); Write(pairs[i + 1]); Check();
                }
            }
            private void Write(object value)
            {
                if (value == null) { _text.Append("null"); return; }
                if (value is JsonNumber) { _text.Append(((JsonNumber)value).Value.ToString(CultureInfo.InvariantCulture)); return; }
                if (value is bool) { _text.Append((bool)value ? "true" : "false"); return; }
                var array = value as List<string>;
                if (array != null)
                {
                    _text.Append('[');
                    for (int i = 0; i < array.Count; i++) { if (i != 0) { _text.Append(','); } Quote(array[i]); Check(); }
                    _text.Append(']'); return;
                }
                var exact = value as ExactValue;
                if (exact != null)
                {
                    // Guard before decimal conversion, including unsupported oversized external values.
                    GuardInteger(exact.Numerator); GuardInteger(exact.Denominator); Quote(exact.ToString()); return;
                }
                if (value is BigInteger) { GuardInteger((BigInteger)value); }
                string text = value is IFormattable ? ((IFormattable)value).ToString(null, CultureInfo.InvariantCulture) : (string)value;
                Quote(text);
            }
            private static void GuardInteger(BigInteger value)
            { if (BigInteger.Abs(value) >= BigInteger.Pow(10, MaximumFieldBytes)) { throw new FrameFailure("Oversize"); } }
            private void Quote(string value)
            {
                if (value == null) { _text.Append("null"); return; }
                if (value.Length > MaximumFieldBytes || Encoding.UTF8.GetByteCount(value) > MaximumFieldBytes) { throw new FrameFailure("Oversize"); }
                _text.Append('"');
                for (int i = 0; i < value.Length; i++)
                {
                    char ch = value[i];
                    if (ch == '"' || ch == '\\') { _text.Append('\\').Append(ch); }
                    else if (char.IsSurrogate(ch))
                    {
                        if (!char.IsHighSurrogate(ch) || i + 1 >= value.Length || !char.IsLowSurrogate(value[i + 1])) { throw new FrameFailure("FormatFailed"); }
                        _text.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        _text.Append("\\u").Append(((int)value[++i]).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else if (ch < 32) { _text.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture)); }
                    else { _text.Append(ch); }
                }
                _text.Append('"');
            }
            private void Check() { if (Encoding.UTF8.GetByteCount(_text.ToString()) + 1 > MaximumLineBytes) { throw new FrameFailure("Oversize"); } }
            public string Finish() { Check(); return _text.ToString() + "}"; }
        }
    }
}
