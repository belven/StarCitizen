using System.Windows;
using Sc.Game.Telemetry.V1;

namespace StarCitizen
{
    public partial class Contracts : Window
    {
        private uint lastRevision;
        private ActorContract? currentContract;

        public Contracts()
        {
            InitializeComponent();
            SizeToContent = SizeToContent.WidthAndHeight;
        }

        public void UpdateTrackedContract(ActorContract trackedContract)
        {
            if (trackedContract.Revision != lastRevision)
            {
                lastRevision = trackedContract.Revision;
                currentContract = trackedContract;
                ContractName.Content = currentContract.Details.Title;
                ContractDetails.Content = currentContract.Details.CurrentObjective?.Text;
            }
        }
    }
}
