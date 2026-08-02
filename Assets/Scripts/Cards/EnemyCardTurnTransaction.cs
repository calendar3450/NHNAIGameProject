using System;
using System.Collections.Generic;
using Game.Core.Events;
using Game.Core.Runtime;
using Game.Enemies;

namespace Game.Cards
{
    public enum EnemyCardTurnCommitStage
    {
        BeforeCommit = 0,
        ActorStateApplied = 1,
        PlayerStateApplied = 2,
        ActorBlockApplied = 3,
        PlayerBlockApplied = 4,
        ReactionApplied = 5
    }

    public sealed class EnemyCardTurnTransactionResult
    {
        private readonly Action _rollback;
        private readonly Func<IReadOnlyList<Exception>> _publish;
        private bool _isPublished;
        private bool _isRolledBack;

        internal EnemyCardTurnTransactionResult(
            EnemyActionResult actionResult,
            int burnStacksBeforeTick,
            DamageResult? actionEndStatusDamage,
            Action rollback,
            Func<IReadOnlyList<Exception>> publish)
        {
            ActionResult = actionResult
                ?? throw new ArgumentNullException(nameof(actionResult));
            BurnStacksBeforeTick = burnStacksBeforeTick;
            ActionEndStatusDamage = actionEndStatusDamage;
            _rollback = rollback ?? throw new ArgumentNullException(nameof(rollback));
            _publish = publish ?? throw new ArgumentNullException(nameof(publish));
            ObserverExceptions = Array.Empty<Exception>();
        }

        public EnemyActionResult ActionResult { get; }
        public int BurnStacksBeforeTick { get; }
        public DamageResult? ActionEndStatusDamage { get; }
        public IReadOnlyList<Exception> ObserverExceptions { get; private set; }

        internal IReadOnlyList<Exception> PublishObservers()
        {
            if (_isPublished || _isRolledBack)
            {
                return ObserverExceptions;
            }

            _isPublished = true;
            ObserverExceptions = _publish();
            return ObserverExceptions;
        }

        internal void Rollback()
        {
            if (_isPublished || _isRolledBack)
            {
                return;
            }

            _rollback();
            _isRolledBack = true;
        }
    }

    /// <summary>
    /// Calculates on isolated copies, commits live state silently, and replays the
    /// exact observer journal only after the caller has committed turn metadata.
    /// </summary>
    public sealed class EnemyCardTurnTransaction
    {
        private readonly Action<EnemyCardTurnCommitStage> _commitStageObserver;

        public EnemyCardTurnTransaction(
            Action<EnemyCardTurnCommitStage> commitStageObserver = null)
        {
            _commitStageObserver = commitStageObserver;
        }

        public IReadOnlyList<Exception> AdvancePlayerWindowStatuses(
            PlayerState player,
            BlockRuntime playerBlockRuntime,
            DamageResolver committedDamageResolver)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            if (playerBlockRuntime == null)
            {
                throw new ArgumentNullException(nameof(playerBlockRuntime));
            }
            if (committedDamageResolver == null)
            {
                throw new ArgumentNullException(nameof(committedDamageResolver));
            }
            if (!ReferenceEquals(playerBlockRuntime.Owner, player))
            {
                throw new ArgumentException(
                    "The player Block runtime belongs to another combatant.",
                    nameof(playerBlockRuntime));
            }

            CombatantStateSnapshot playerBefore = player.CaptureSnapshot();
            BlockRuntimeSnapshot blockBefore = playerBlockRuntime.CaptureSnapshot();
            var playerCopy = new PlayerState(player.MaxHealth);
            playerCopy.ApplySnapshotSilently(playerBefore);

            using (var blockCopy = new BlockRuntime(
                       playerCopy,
                       playerBlockRuntime.DurationUnits))
            {
                blockCopy.ApplySnapshotSilently(blockBefore);
                var journal = new ObserverJournal();
                journal.ObserveCombatant(playerCopy, player);
                journal.ObserveBlockRuntime(blockCopy, playerBlockRuntime);
                var calculationDamageResolver = new DamageResolver();

                StatusEffects.AdvanceCardTurn(
                    playerCopy,
                    calculationDamageResolver);

                CombatantStateSnapshot playerAfter = playerCopy.CaptureSnapshot();
                BlockRuntimeSnapshot blockAfter = blockCopy.CaptureSnapshot();
                try
                {
                    NotifyStage(EnemyCardTurnCommitStage.BeforeCommit);
                    player.ApplySnapshotSilently(playerAfter);
                    NotifyStage(EnemyCardTurnCommitStage.PlayerStateApplied);
                    playerBlockRuntime.ApplySnapshotSilently(blockAfter);
                    NotifyStage(EnemyCardTurnCommitStage.PlayerBlockApplied);
                }
                catch
                {
                    player.ApplySnapshotSilently(playerBefore);
                    playerBlockRuntime.ApplySnapshotSilently(blockBefore);
                    throw;
                }

                return journal.Publish();
            }
        }

        public EnemyCardTurnTransactionResult Execute(
            EnemyActionData legacyAction,
            EnemyCardPatternStepData cardAction,
            EnemyState actor,
            PlayerState player,
            BlockRuntime actorBlockRuntime,
            BlockRuntime playerBlockRuntime,
            CardAttackReactionRuntime attackReactionRuntime,
            DamageResolver committedDamageResolver,
            bool deferObserverPublication = false)
        {
            ValidateArguments(
                legacyAction,
                cardAction,
                actor,
                player,
                actorBlockRuntime,
                playerBlockRuntime,
                committedDamageResolver);

            CombatantStateSnapshot actorBefore = actor.CaptureSnapshot();
            CombatantStateSnapshot playerBefore = player.CaptureSnapshot();
            BlockRuntimeSnapshot actorBlockBefore = actorBlockRuntime.CaptureSnapshot();
            BlockRuntimeSnapshot playerBlockBefore = playerBlockRuntime.CaptureSnapshot();
            CardAttackReactionSnapshot? reactionBefore =
                attackReactionRuntime?.CaptureSnapshot();

            var actorCopy = new EnemyState(
                actor.EnemyId,
                actor.DefinitionId,
                actor.MaxHealth);
            var playerCopy = new PlayerState(player.MaxHealth);
            actorCopy.ApplySnapshotSilently(actorBefore);
            playerCopy.ApplySnapshotSilently(playerBefore);

            using (var actorBlockCopy = new BlockRuntime(
                       actorCopy,
                       actorBlockRuntime.DurationUnits))
            using (var playerBlockCopy = new BlockRuntime(
                       playerCopy,
                       playerBlockRuntime.DurationUnits))
            {
                actorBlockCopy.ApplySnapshotSilently(actorBlockBefore);
                playerBlockCopy.ApplySnapshotSilently(playerBlockBefore);
                var journal = new ObserverJournal();
                journal.ObserveCombatant(actorCopy, actor);
                journal.ObserveCombatant(playerCopy, player);
                journal.ObserveBlockRuntime(actorBlockCopy, actorBlockRuntime);
                journal.ObserveBlockRuntime(playerBlockCopy, playerBlockRuntime);

                var calculationDamageResolver = new DamageResolver();
                calculationDamageResolver.AttackResolved += args =>
                    journal.RecordAttack(
                        committedDamageResolver,
                        args.Request,
                        args.Source,
                        args.Target,
                        actor,
                        player,
                        args.Result);
                var resolver = new EnemyCardActionResolver(
                    calculationDamageResolver);
                CardAttackReactionRuntime reactionCopy = null;
                try
                {
                    if (reactionBefore.HasValue)
                    {
                        reactionCopy = new CardAttackReactionRuntime(
                            calculationDamageResolver);
                        reactionCopy.ApplySnapshot(reactionBefore.Value);
                        reactionCopy.BeginEnemyAction(playerCopy, actorCopy);
                    }

                    EnemyActionResult actionResult = cardAction == null
                        ? resolver.Resolve(legacyAction, actorCopy, playerCopy)
                        : resolver.Resolve(
                            cardAction,
                            actorCopy,
                            playerCopy,
                            actorBlockCopy);

                    reactionCopy?.EndEnemyAction();
                    int burnStacksBeforeTick =
                        StatusEffects.GetBurnStacks(actorCopy);
                    DamageResult? actionEndStatusDamage =
                        StatusEffects.AdvanceCardTurn(
                            actorCopy,
                            calculationDamageResolver);
                    playerBlockCopy.AdvanceUnit();

                    CombatantStateSnapshot actorAfter = actorCopy.CaptureSnapshot();
                    CombatantStateSnapshot playerAfter = playerCopy.CaptureSnapshot();
                    BlockRuntimeSnapshot actorBlockAfter = actorBlockCopy.CaptureSnapshot();
                    BlockRuntimeSnapshot playerBlockAfter = playerBlockCopy.CaptureSnapshot();
                    CardAttackReactionSnapshot? reactionAfter =
                        reactionCopy?.CaptureSnapshot();

                    Action rollback = () =>
                    {
                        actor.ApplySnapshotSilently(actorBefore);
                        player.ApplySnapshotSilently(playerBefore);
                        actorBlockRuntime.ApplySnapshotSilently(actorBlockBefore);
                        playerBlockRuntime.ApplySnapshotSilently(playerBlockBefore);
                        if (reactionBefore.HasValue)
                        {
                            attackReactionRuntime.ApplySnapshot(reactionBefore.Value);
                        }
                    };

                    try
                    {
                        NotifyStage(EnemyCardTurnCommitStage.BeforeCommit);
                        actor.ApplySnapshotSilently(actorAfter);
                        NotifyStage(EnemyCardTurnCommitStage.ActorStateApplied);
                        player.ApplySnapshotSilently(playerAfter);
                        NotifyStage(EnemyCardTurnCommitStage.PlayerStateApplied);
                        actorBlockRuntime.ApplySnapshotSilently(actorBlockAfter);
                        NotifyStage(EnemyCardTurnCommitStage.ActorBlockApplied);
                        playerBlockRuntime.ApplySnapshotSilently(playerBlockAfter);
                        NotifyStage(EnemyCardTurnCommitStage.PlayerBlockApplied);
                        if (reactionAfter.HasValue)
                        {
                            attackReactionRuntime.ApplySnapshot(reactionAfter.Value);
                        }
                        NotifyStage(EnemyCardTurnCommitStage.ReactionApplied);
                    }
                    catch
                    {
                        rollback();
                        throw;
                    }

                    var result = new EnemyCardTurnTransactionResult(
                        actionResult,
                        burnStacksBeforeTick,
                        actionEndStatusDamage,
                        rollback,
                        journal.Publish);
                    if (!deferObserverPublication)
                    {
                        result.PublishObservers();
                    }

                    return result;
                }
                finally
                {
                    reactionCopy?.EndEnemyAction();
                    reactionCopy?.Dispose();
                }
            }
        }

        private void NotifyStage(EnemyCardTurnCommitStage stage)
        {
            _commitStageObserver?.Invoke(stage);
        }

        private static void ValidateArguments(
            EnemyActionData legacyAction,
            EnemyCardPatternStepData cardAction,
            EnemyState actor,
            PlayerState player,
            BlockRuntime actorBlockRuntime,
            BlockRuntime playerBlockRuntime,
            DamageResolver committedDamageResolver)
        {
            if (actor == null) throw new ArgumentNullException(nameof(actor));
            if (player == null) throw new ArgumentNullException(nameof(player));
            if (actorBlockRuntime == null)
            {
                throw new ArgumentNullException(nameof(actorBlockRuntime));
            }
            if (playerBlockRuntime == null)
            {
                throw new ArgumentNullException(nameof(playerBlockRuntime));
            }
            if (committedDamageResolver == null)
            {
                throw new ArgumentNullException(nameof(committedDamageResolver));
            }
            if (!ReferenceEquals(actorBlockRuntime.Owner, actor))
            {
                throw new ArgumentException(
                    "The actor Block runtime belongs to another combatant.",
                    nameof(actorBlockRuntime));
            }
            if (!ReferenceEquals(playerBlockRuntime.Owner, player))
            {
                throw new ArgumentException(
                    "The player Block runtime belongs to another combatant.",
                    nameof(playerBlockRuntime));
            }
            if ((legacyAction == null) == (cardAction == null))
            {
                throw new ArgumentException(
                    "Exactly one enemy action definition is required.");
            }
        }

        private sealed class ObserverJournal
        {
            private readonly List<Action<List<Exception>>> _entries =
                new List<Action<List<Exception>>>();
            private readonly Dictionary<CombatantState, BlockRuntimePair>
                _blockRuntimeByOwner =
                    new Dictionary<CombatantState, BlockRuntimePair>();

            public void ObserveCombatant(
                CombatantState calculated,
                CombatantState committed)
            {
                calculated.OnHealthChanged += args =>
                    AddCombatantEvent(
                        calculated,
                        committed,
                        errors => committed.PublishCommittedHealthChange(
                            args,
                            errors));
                calculated.OnBlockChanged += args =>
                    AddCombatantEvent(
                        calculated,
                        committed,
                        errors => committed.PublishCommittedBlockChange(
                            args,
                            errors));
                var statusRecorder = new StatusEventRecorder(
                    calculated,
                    committed,
                    this);
                calculated.OnStatusEffectsChanged += statusRecorder.Record;
                calculated.OnDied += () =>
                    AddCombatantEvent(
                        calculated,
                        committed,
                        committed.PublishCommittedDeath);
            }

            public void ObserveBlockRuntime(
                BlockRuntime calculated,
                BlockRuntime committed)
            {
                _blockRuntimeByOwner[calculated.Owner] =
                    new BlockRuntimePair(calculated, committed);
                calculated.OnGranted += result =>
                    AddBlockRuntimeEvent(
                        calculated,
                        committed,
                        errors => committed.PublishCommittedGrant(
                            result,
                            errors));
            }

            public void RecordAttack(
                DamageResolver resolver,
                DamageRequest request,
                CombatantState calculatedSource,
                CombatantState calculatedTarget,
                CombatantState source,
                CombatantState target,
                DamageResult result)
            {
                CombatantStateSnapshot sourceAtEvent =
                    calculatedSource.CaptureSnapshot();
                CombatantStateSnapshot targetAtEvent =
                    calculatedTarget.CaptureSnapshot();
                bool hasSourceBlock = _blockRuntimeByOwner.TryGetValue(
                    calculatedSource,
                    out BlockRuntimePair sourceBlock);
                bool hasTargetBlock = _blockRuntimeByOwner.TryGetValue(
                    calculatedTarget,
                    out BlockRuntimePair targetBlock);
                BlockRuntimeSnapshot sourceBlockAtEvent = hasSourceBlock
                    ? sourceBlock.Calculated.CaptureSnapshot()
                    : default;
                BlockRuntimeSnapshot targetBlockAtEvent = hasTargetBlock
                    ? targetBlock.Calculated.CaptureSnapshot()
                    : default;
                _entries.Add(errors =>
                {
                    CombatantStateSnapshot finalSource = source.CaptureSnapshot();
                    CombatantStateSnapshot finalTarget = target.CaptureSnapshot();
                    BlockRuntimeSnapshot finalSourceBlock = hasSourceBlock
                        ? sourceBlock.Committed.CaptureSnapshot()
                        : default;
                    BlockRuntimeSnapshot finalTargetBlock = hasTargetBlock
                        ? targetBlock.Committed.CaptureSnapshot()
                        : default;
                    try
                    {
                        source.ApplySnapshotSilently(sourceAtEvent);
                        target.ApplySnapshotSilently(targetAtEvent);
                        if (hasSourceBlock)
                        {
                            sourceBlock.Committed.ApplySnapshotSilently(
                                sourceBlockAtEvent);
                        }
                        if (hasTargetBlock)
                        {
                            targetBlock.Committed.ApplySnapshotSilently(
                                targetBlockAtEvent);
                        }
                        errors.AddRange(resolver.PublishCommittedAttack(
                            request,
                            source,
                            target,
                            result));
                    }
                    finally
                    {
                        source.ApplySnapshotSilently(finalSource);
                        target.ApplySnapshotSilently(finalTarget);
                        if (hasSourceBlock)
                        {
                            sourceBlock.Committed.ApplySnapshotSilently(
                                finalSourceBlock);
                        }
                        if (hasTargetBlock)
                        {
                            targetBlock.Committed.ApplySnapshotSilently(
                                finalTargetBlock);
                        }
                    }
                });
            }

            public void AddCombatantEvent(
                CombatantState calculated,
                CombatantState committed,
                Action<List<Exception>> publish)
            {
                CombatantStateSnapshot stateAtEvent =
                    calculated.CaptureSnapshot();
                bool hasBlockRuntime = _blockRuntimeByOwner.TryGetValue(
                    calculated,
                    out BlockRuntimePair blockRuntime);
                BlockRuntimeSnapshot blockAtEvent = hasBlockRuntime
                    ? blockRuntime.Calculated.CaptureSnapshot()
                    : default;
                _entries.Add(errors =>
                {
                    CombatantStateSnapshot finalState =
                        committed.CaptureSnapshot();
                    BlockRuntimeSnapshot finalBlock = hasBlockRuntime
                        ? blockRuntime.Committed.CaptureSnapshot()
                        : default;
                    try
                    {
                        committed.ApplySnapshotSilently(stateAtEvent);
                        if (hasBlockRuntime)
                        {
                            blockRuntime.Committed.ApplySnapshotSilently(
                                blockAtEvent);
                        }
                        publish(errors);
                    }
                    finally
                    {
                        committed.ApplySnapshotSilently(finalState);
                        if (hasBlockRuntime)
                        {
                            blockRuntime.Committed.ApplySnapshotSilently(
                                finalBlock);
                        }
                    }
                });
            }

            private void AddBlockRuntimeEvent(
                BlockRuntime calculated,
                BlockRuntime committed,
                Action<List<Exception>> publish)
            {
                CombatantStateSnapshot ownerAtEvent =
                    calculated.Owner.CaptureSnapshot();
                BlockRuntimeSnapshot runtimeAtEvent =
                    calculated.CaptureSnapshot();
                _entries.Add(errors =>
                {
                    CombatantStateSnapshot finalOwner =
                        committed.Owner.CaptureSnapshot();
                    BlockRuntimeSnapshot finalRuntime =
                        committed.CaptureSnapshot();
                    try
                    {
                        committed.Owner.ApplySnapshotSilently(ownerAtEvent);
                        committed.ApplySnapshotSilently(runtimeAtEvent);
                        publish(errors);
                    }
                    finally
                    {
                        committed.Owner.ApplySnapshotSilently(finalOwner);
                        committed.ApplySnapshotSilently(finalRuntime);
                    }
                });
            }

            private sealed class BlockRuntimePair
            {
                public BlockRuntimePair(
                    BlockRuntime calculated,
                    BlockRuntime committed)
                {
                    Calculated = calculated;
                    Committed = committed;
                }

                public BlockRuntime Calculated { get; }
                public BlockRuntime Committed { get; }
            }

            public IReadOnlyList<Exception> Publish()
            {
                var errors = new List<Exception>();
                for (int index = 0; index < _entries.Count; index++)
                {
                    _entries[index](errors);
                }
                return errors.AsReadOnly();
            }
        }

        private sealed class StatusEventRecorder
        {
            private readonly CombatantState _calculated;
            private readonly CombatantState _committed;
            private readonly ObserverJournal _journal;
            private Dictionary<string, StatusValue> _previous;

            public StatusEventRecorder(
                CombatantState calculated,
                CombatantState committed,
                ObserverJournal journal)
            {
                _calculated = calculated;
                _committed = committed;
                _journal = journal;
                _previous = Capture(calculated);
            }

            public void Record(StatusEffectsChangedEventArgs args)
            {
                Dictionary<string, StatusValue> current = Capture(_calculated);
                if (!string.IsNullOrWhiteSpace(args.StatusEffectId))
                {
                    Add(args.Kind, args.StatusEffectId);
                }
                else
                {
                    foreach (KeyValuePair<string, StatusValue> pair in _previous)
                    {
                        if (!current.TryGetValue(pair.Key, out StatusValue value))
                        {
                            Add(StatusEffectsChangeKind.Removed, pair.Key);
                        }
                        else if (!pair.Value.Equals(value))
                        {
                            Add(StatusEffectsChangeKind.Advanced, pair.Key);
                        }
                    }
                    foreach (KeyValuePair<string, StatusValue> pair in current)
                    {
                        if (!_previous.ContainsKey(pair.Key))
                        {
                            Add(StatusEffectsChangeKind.Applied, pair.Key);
                        }
                    }
                }
                _previous = current;
            }

            private void Add(StatusEffectsChangeKind kind, string id)
            {
                var committedArgs = new StatusEffectsChangedEventArgs(kind, id);
                _journal.AddCombatantEvent(
                    _calculated,
                    _committed,
                    errors => _committed.PublishCommittedStatusChange(
                        committedArgs,
                        errors));
            }

            private static Dictionary<string, StatusValue> Capture(
                CombatantState state)
            {
                var values = new Dictionary<string, StatusValue>();
                for (int index = 0; index < state.StatusEffects.Count; index++)
                {
                    StatusEffectRuntime status = state.StatusEffects[index];
                    values[status.StatusEffectId] = new StatusValue(status);
                }
                return values;
            }
        }

        private readonly struct StatusValue : IEquatable<StatusValue>
        {
            public StatusValue(StatusEffectRuntime status)
            {
                Strength = status.Strength;
                RemainingUnits = status.RemainingUnits;
                StackCount = status.StackCount;
                Progress = status.UnitProgressSeconds;
                SourceId = status.SourceId;
            }

            private int Strength { get; }
            private int RemainingUnits { get; }
            private int StackCount { get; }
            private float Progress { get; }
            private string SourceId { get; }

            public bool Equals(StatusValue other)
            {
                return Strength == other.Strength
                    && RemainingUnits == other.RemainingUnits
                    && StackCount == other.StackCount
                    && Progress.Equals(other.Progress)
                    && SourceId == other.SourceId;
            }
        }
    }
}
