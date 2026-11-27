using ProjectL.Systems.DataBaseSystem.Data.Common;
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Item;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Shop;

namespace ProjectL.Systems.DataBaseSystem.Data.InGame.Table.Stage.Enhancement
{
    public sealed class EnhancementStageDetail : IStageData
    {
        public StageType StageType => StageType.Shop;
        /// <summary>미설정이면 null이며, 새 방문 진입은 기존 Core 경계에서 거절한다.</summary>
        public TrainingPrices TrainingPrices { get; }

        /// <summary>
        /// 훈련 가격이 설정되어 새 방문을 열 수 있다. 맵 생성 후보·노드 진입·상점 진입이 함께 쓰는 판정이다.
        /// 거짓이면 생성기가 후보에서 빼므로, 그 스테이지만으로는 강화 출현 규칙을 채울 수 없다(부트 맵 검사가 거절).
        /// </summary>
        public bool OpensTraining => TrainingPrices != null;

        public EnhancementStageDetail(TrainingPrices trainingPrices = null)
        {
            TrainingPrices = trainingPrices;
        }

        public void Validate()
        {
            // 설정된 가격은 TrainingPrices 생성자가 검증하며, 미설정도 DB 로딩은 허용한다.
        }
    }
}
