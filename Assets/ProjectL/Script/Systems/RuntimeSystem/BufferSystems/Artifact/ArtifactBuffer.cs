#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using ProjectL.Framework.Composition;
using ProjectL.Framework.SystemBase;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Artifact;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Results;

namespace ProjectL.Systems.RuntimeSystem.BufferSystems.Artifact
{
    #region 서비스

    public interface IArtifactBufferReadSink : IServiceModule
    {
        ArtifactBufferSnapshot Current { get; }
    }

    public interface IArtifactInitializationWriteSink : IServiceModule
    {
        bool TryInitialize(ArtifactState initialState);
        bool TryInitialize(ArtifactState initialState, IReadOnlyList<ArtifactDefinition> definitions);
    }

    public interface IArtifactEditWriteSink : IServiceModule
    {
        void PublishEdit(ArtifactEditProposal proposal);
    }

    public interface IArtifactPreviewWriteSink : IServiceModule
    {
        void PublishPreview(ArtifactPlacementPreview preview);
    }

    public interface IArtifactEditResultReadSink : IServiceModule
    {
        ArtifactActionResult? LastEditResult { get; }
    }

    public interface IArtifactPreviewReadSink : IServiceModule
    {
        ArtifactPlacementPreview? LastPreview { get; }
    }

    #endregion

    #region 시스템 모듈

    internal sealed class ArtifactBuffer :
        IArtifactBufferReadSink,
        IArtifactInitializationWriteSink,
        IArtifactEditWriteSink,
        IArtifactPreviewWriteSink,
        IArtifactEditResultReadSink,
        IArtifactPreviewReadSink,
        IExportSystemServices, IArtifactCommandResultReadSink, IArtifactCommandResultStore
    {
        public int HandledCommandNumber => LastCommand?.RequestNumber ?? 0;
        public int AnsweredPreviewNumber => LastAnsweredPreview?.RequestNumber ?? 0;
        public ArtifactCommandResult? LastCommand { get; private set; }
        public ArtifactPreviewResult? LastAnsweredPreview { get; private set; }

        public void PublishCommand(int number, ArtifactView.ArtifactViewCommandData data, ArtifactEditProposal proposal)
        {
            if (number <= HandledCommandNumber) throw new ArgumentOutOfRangeException(nameof(number));
            data.Validate();
            if (proposal == null) throw new ArgumentNullException(nameof(proposal));
            var result = new ArtifactCommandResult(number, data, proposal.Result);
            // PublishEdit가 복사와 검증을 마친 뒤에는 예외가 없는 값 대입만 남깁니다.
            PublishEdit(proposal);
            LastCommand = result;
        }

        public void PublishAnswer(int number, ArtifactView.ArtifactViewPreviewData data, ArtifactPlacementPreview? preview)
        {
            if (number <= AnsweredPreviewNumber) throw new ArgumentOutOfRangeException(nameof(number));
            data.Validate();
            EnsureInitialized();
            if (preview == null && data.Kind != ArtifactView.ArtifactViewCommandKind.Move)
                throw new ArgumentException("프리뷰 생략은 미배치 이동 요청에만 허용합니다.", nameof(preview));
            var result = new ArtifactPreviewResult(number, data, preview);
            LastPreview = preview;
            LastAnsweredPreview = result;
        }

        private ArtifactBufferSnapshot _current = ArtifactBufferSnapshot.Empty;

        public ArtifactBufferSnapshot Current => _current;
        public ArtifactActionResult? LastEditResult { get; private set; }
        public ArtifactPlacementPreview? LastPreview { get; private set; }

        public bool TryInitialize(ArtifactState initialState) =>
            TryInitialize(initialState, Array.Empty<ArtifactDefinition>());

        public bool TryInitialize(ArtifactState initialState, IReadOnlyList<ArtifactDefinition> definitions)
        {
            if (initialState == null) throw new ArgumentNullException(nameof(initialState));
            if (_current.IsInitialized) return false;
            if (definitions == null) throw new ArgumentNullException(nameof(definitions));
            _current = new ArtifactBufferSnapshot(initialState, definitions.ToDictionary(definition => definition.ArtifactId));
            return true;
        }

        public void PublishEdit(ArtifactEditProposal proposal)
        {
            if (proposal == null) throw new ArgumentNullException(nameof(proposal));
            EnsureInitialized();

            // 검증과 복사를 모두 마친 뒤 상태와 결과를 함께 게시한다.
            ArtifactBufferSnapshot next = proposal.Result.Succeeded
                ? _current.WithState(proposal.State!) : _current;
            _current = next;
            LastEditResult = proposal.Result;
            LastPreview = null;
        }

        public void PublishPreview(ArtifactPlacementPreview preview)
        {
            if (preview == null) throw new ArgumentNullException(nameof(preview));
            EnsureInitialized();
            LastPreview = preview;
        }

        private void EnsureInitialized()
        {
            if (!_current.IsInitialized)
                throw new InvalidOperationException("아티팩트 상태를 먼저 초기화해야 합니다.");
        }

        public void ExportServices(ISystemWriteSink sink)
        {
            sink.AddService<IArtifactCommandResultReadSink>(this);
            sink.AddService<IArtifactCommandResultStore>(this);
            sink.AddService<IArtifactBufferReadSink>(this);
            sink.AddService<IArtifactInitializationWriteSink>(this);
            sink.AddService<IArtifactEditWriteSink>(this);
            sink.AddService<IArtifactPreviewWriteSink>(this);
            sink.AddService<IArtifactEditResultReadSink>(this);
            sink.AddService<IArtifactPreviewReadSink>(this);
        }
    }

    #endregion
}
