using System;
using System.Collections.Generic;
using System.Numerics;
using MorakMorak.Contracts;
using static MorakMorak.Infrastructure.PolicyProfileJson;
using static MorakMorak.Infrastructure.ProgressSaveScalars;

namespace MorakMorak.Infrastructure
{
    public sealed class ProgressSaveTimeReader
    {
        private static readonly string[] TimeFields = { "activePlay", "simulation", "lastCompletedReceipt", "headConsumed", "pending" };
        private static readonly string[] PendingFields = { "receipt", "route", "duration", "productionIds", "context", "offlineSpan" };
        private static readonly string[] PendingContextFields = { "definitionIdentity", "revision" };
        private static readonly string[] ObservationFields = { "revision", "utcStatus", "utcTicks", "diagnostic" };
        private static readonly string[] LifecycleFields = { "paused", "suspended", "closed", "timeFaulted", "wallStartUtcTicks", "boundaryDiagnostic", "excludedWallDuration" };
        private static readonly string[] CaptureFields = { "gameplayRevision", "observationRevision" };

        public FeatureValidationResult<ProgressSaveTime> ReadTime(object value)
        {
            return ReadTime(value, new ProgressSaveReadWork());
        }

        internal FeatureValidationResult<ProgressSaveTime> ReadTime(object value, ProgressSaveReadWork work)
        {
            const string path = "#/payload/time";
            const string headPath = path + "/headConsumed";
            try
            {
                var fields = Object(value, path);
                Fields(fields, path, TimeFields);
                ExactValue activePlay = ReadRatio(fields["activePlay"], path + "/activePlay", work);
                ExactValue simulation = ReadRatio(fields["simulation"], path + "/simulation", work);
                long lastCompleted = ReadSequence(fields["lastCompletedReceipt"], path + "/lastCompletedReceipt");
                ExactValue headConsumed = ReadRatio(fields["headConsumed"], headPath, work);
                var pending = ReadPending(fields["pending"], path + "/pending", lastCompleted, work);
                if (pending.Count == 0 ? !headConsumed.Numerator.IsZero : Compare(headConsumed, pending[0].Duration, headPath, work) >= 0)
                {
                    throw new InvalidField("InvalidProgress", headPath);
                }

                return FeatureValidationResult<ProgressSaveTime>.Success(new ProgressSaveTime(activePlay, simulation, lastCompleted, headConsumed, pending));
            }
            catch (InvalidField error)
            {
                return Failure<ProgressSaveTime>(error.Code, error.Field);
            }
        }

        public FeatureValidationResult<ProgressSaveObservation> ReadObservation(object value)
        {
            const string path = "#/payload/observation";
            try
            {
                var fields = Object(value, path);
                Fields(fields, path, ObservationFields);
                long revision = ReadSequence(fields["revision"], path + "/revision");
                var status = ReadMeasurement(fields["utcStatus"], path + "/utcStatus");
                long? ticks = ReadUtc(fields["utcTicks"], path + "/utcTicks");
                string diagnostic = ReadOptionalDiagnostic(fields["diagnostic"], path + "/diagnostic");
                CheckUtcPair(status, ticks, diagnostic, path);

                return FeatureValidationResult<ProgressSaveObservation>.Success(new ProgressSaveObservation(revision, status, ticks, diagnostic));
            }
            catch (InvalidField error)
            {
                return Failure<ProgressSaveObservation>(error.Code, error.Field);
            }
        }

        public FeatureValidationResult<ProgressSaveLifecycle> ReadLifecycle(object value)
        {
            return ReadLifecycle(value, new ProgressSaveReadWork());
        }

        internal FeatureValidationResult<ProgressSaveLifecycle> ReadLifecycle(object value, ProgressSaveReadWork work)
        {
            const string path = "#/payload/lifecycle";
            const string wallPath = path + "/wallStartUtcTicks";
            try
            {
                var fields = Object(value, path);
                Fields(fields, path, LifecycleFields);
                bool paused = ReadFlag(fields["paused"], path + "/paused");
                bool suspended = ReadFlag(fields["suspended"], path + "/suspended");
                bool closed = ReadFlag(fields["closed"], path + "/closed");
                bool timeFaulted = ReadFlag(fields["timeFaulted"], path + "/timeFaulted");
                long? wallStart = ReadUtc(fields["wallStartUtcTicks"], wallPath);
                if (!suspended && wallStart.HasValue)
                {
                    throw new InvalidField(InvalidProvenance, wallPath);
                }

                string diagnostic = ReadOptionalDiagnostic(fields["boundaryDiagnostic"], path + "/boundaryDiagnostic");
                object duration = fields["excludedWallDuration"];
                ExactValue excluded = duration == null ? null : ReadRatio(duration, path + "/excludedWallDuration", work);
                return FeatureValidationResult<ProgressSaveLifecycle>.Success(new ProgressSaveLifecycle(paused, suspended, closed, timeFaulted,
                    wallStart, diagnostic, excluded));
            }
            catch (InvalidField error)
            {
                return Failure<ProgressSaveLifecycle>(error.Code, error.Field);
            }
        }

        public FeatureValidationResult<ProgressSaveCapture> ReadCapture(object value)
        {
            const string path = "#/payload/capture";
            try
            {
                var fields = Object(value, path);
                Fields(fields, path, CaptureFields);
                long gameplayRevision = ReadSequence(fields["gameplayRevision"], path + "/gameplayRevision");
                long observationRevision = ReadSequence(fields["observationRevision"], path + "/observationRevision");
                return FeatureValidationResult<ProgressSaveCapture>.Success(new ProgressSaveCapture(gameplayRevision, observationRevision));
            }
            catch (InvalidField error)
            {
                return Failure<ProgressSaveCapture>(error.Code, error.Field);
            }
        }

        private static List<ProgressSaveTime.PendingSegment> ReadPending(object value, string path, long lastCompleted, ProgressSaveReadWork work)
        {
            object[] items = ArrayValue(value, path);
            if (items.Length > SessionTimeState.MaximumPendingSegments)
            {
                throw new InvalidField("PendingTimeCapacityExceeded", path);
            }

            var pending = new List<ProgressSaveTime.PendingSegment>(items.Length);
            long previous = lastCompleted;
            for (int index = 0; index < items.Length; index++)
            {
                string itemPath = Item(path, index);
                var fields = Object(items[index], itemPath);
                Fields(fields, itemPath, PendingFields);
                long receipt = ReadSequence(fields["receipt"], itemPath + "/receipt", positive: true);
                if (previous == long.MaxValue || receipt != previous + 1)
                {
                    throw new InvalidField("InvalidTimeSequence", itemPath + "/receipt");
                }

                var route = ReadRoute(fields["route"], itemPath + "/route");
                ExactValue duration = ReadRatio(fields["duration"], itemPath + "/duration", work, positive: true);
                var ids = ReadProductionIds(fields["productionIds"], itemPath + "/productionIds");
                var context = ReadContext(fields["context"], itemPath + "/context");
                var span = ReadSpan(fields["offlineSpan"], itemPath + "/offlineSpan", route, duration, work);
                pending.Add(new ProgressSaveTime.PendingSegment(receipt, route, duration, ids, context, span));
                previous = receipt;
            }

            return pending;
        }

        private static ProgressSaveTime.PendingRoute ReadRoute(object value, string path)
        {
            switch (value as string)
            {
                case "Running": return ProgressSaveTime.PendingRoute.Running;
                case "GameplayPause": return ProgressSaveTime.PendingRoute.GameplayPause;
                case "Suspended": return ProgressSaveTime.PendingRoute.Suspended;
                case "OfflineAccepted": return ProgressSaveTime.PendingRoute.OfflineAccepted;
                default: throw new InvalidField("InvalidTimeRoute", path);
            }
        }

        private static ProgressSaveTime.PendingContext ReadContext(object value, string path)
        {
            var fields = Object(value, path);
            Fields(fields, path, PendingContextFields);
            return new ProgressSaveTime.PendingContext(ReadDefinitionIdentity(fields["definitionIdentity"], path + "/definitionIdentity"),
                ReadSequence(fields["revision"], path + "/revision"));
        }

        private static ProgressSaveTime.OfflineSpan ReadSpan(object value, string path, ProgressSaveTime.PendingRoute route,
            ExactValue duration, ProgressSaveReadWork work)
        {
            bool offline = route == ProgressSaveTime.PendingRoute.OfflineAccepted;
            if (offline != (value != null))
            {
                throw new InvalidField("InvalidTimeSequence", path);
            }

            if (value == null)
            {
                return null;
            }

            var span = ReadOfflineSpan(value, path, work);
            ExactValue from = span.From;
            ExactValue to = span.To;
            work.Take(path).Consume();
            BigInteger width = to.Numerator * from.Denominator - from.Numerator * to.Denominator;
            if (width.Sign <= 0)
            {
                throw new InvalidField("InvalidTimeSequence", path);
            }

            try
            {
                if (!duration.Equals(ExactValue.Create(width, to.Denominator * from.Denominator)))
                {
                    throw new InvalidField("InvalidTimeSequence", path);
                }
            }
            catch (PolicyException error)
            {
                throw new InvalidField(error.Code, path);
            }

            return span;
        }
    }
}
