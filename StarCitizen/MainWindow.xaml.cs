using Sc.Game.Telemetry.V1;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Xml.Linq;

namespace StarCitizen
{
    public partial class MainWindow
    {
        static readonly string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        static readonly string dataDir = Path.Combine(appData, "BelvensStarCitizenApp");
        static readonly string subsfile = Path.Combine(dataDir, "data.xml");

        internal class WarningState
        {
            public float Threshold { get; init; }
            public Brush Colour { get; init; } = Brushes.Red;
        }

        private readonly TelemetryService telemetry = new();

        private readonly List<Label> flightControls = [];

        private bool isInShip;
        private bool dataReceived;

#pragma warning disable IDE1006 // Naming Styles
        private const int FIRST_COLUMN = 0;
        private const int SECOND_COLUMN = 1;
        private const float MIN_QUANTUM_ALTITUDE = 8000;
        private const string PASSPHRASE_XML_PATH = "passphrase";
#pragma warning restore IDE1006 // Naming Styles

        private Label moneyLabel = new();
        private Label healthLabel = new();
        private Label hungerLabel = new();
        private Label thirstLabel = new();
        private Label oxygenLabel = new();

        private Label speedLabel = new();
        private Label cruiseControlLabel = new();
        private Label landingGearStateLabel = new();
        private Label fuelLabel = new();
        private Label altitudeLabel = new();

        private static Brush defaultLabelColour = Brushes.White;
        private static readonly WarningState OXYGEN_WARNING_STATE = new() { Threshold = 99, Colour = Brushes.Red };
        private static readonly WarningState DEFAULT_WARNING_STATE = new() { Threshold = 60, Colour = Brushes.Yellow };

        private static string startingTitle;
        private static Brush startingBackground;
        private static string passphrase;

        private Contracts contractsWindow = new();

        public MainWindow()
        {
            InitializeComponent();
            SetupUi();
            SetupFiles();
            Connect();
        }

        private void SetupFiles()
        {
            Directory.CreateDirectory(dataDir);

            if (!File.Exists(subsfile))
            {
                var doc = new XDocument(
                    new XElement("BelvensStarCitizenApp",
                        new XComment("This is your generated code from the in game menu"),
                        new XElement(PASSPHRASE_XML_PATH, "Unknown")
                    )
                );
                doc.Save(subsfile);
            }
            else
            {
                var doc = XDocument.Load(subsfile);
                passphrase = doc.Root?.Element(PASSPHRASE_XML_PATH)?.Value ?? "Unknown";
            }
        }

        private void SetupUi()
        {
            Top = 400;
            Left = 1600;
            HorizontalAlignment = HorizontalAlignment.Right;
            AllowsTransparency = true;
            WindowStyle = WindowStyle.None;
            Topmost = true;
            startingTitle = Title;

            contractsWindow.Show();

            Brush noBackground = Brushes.White.Clone();
            noBackground.Opacity = 0.65;
            Background = noBackground;
            startingBackground = Background;

            MainGrid.ColumnDefinitions.Add(new ColumnDefinition() { Width = GridLength.Auto });
            MainGrid.ColumnDefinitions.Add(new ColumnDefinition());

            var row = 0;
            moneyLabel = CreateValueLabel(MainGrid, "Money", "N/A", row++);
            healthLabel = CreateValueLabel(MainGrid, "Health", "N/A", row++);
            hungerLabel = CreateValueLabel(MainGrid, "Hunger", "N/A", row++);
            thirstLabel = CreateValueLabel(MainGrid, "Thirst", "N/A", row++);
            oxygenLabel = CreateValueLabel(MainGrid, "Oxygen", "N/A", row++);

            // Flight
            speedLabel = CreateValueLabel(MainGrid, "Speed", "N/A", row++);
            cruiseControlLabel = CreateValueLabel(MainGrid, "Cruise Control", "N/A", row++);
            landingGearStateLabel = CreateValueLabel(MainGrid, "Landing Gear", "N/A", row++);
            fuelLabel = CreateValueLabel(MainGrid, "Fuel", "N/A", row++);
            altitudeLabel = CreateValueLabel(MainGrid, "Altitude", "N/A", row++);

            flightControls.Add(speedLabel);
            flightControls.Add(cruiseControlLabel);
            flightControls.Add(landingGearStateLabel);
            flightControls.Add(fuelLabel);
            flightControls.Add(altitudeLabel);
            SetFlightDataVisibility(false);

            SizeToContent = SizeToContent.WidthAndHeight;
            defaultLabelColour = moneyLabel.Background;
        }

        private Label CreateValueLabel(Grid grid, string labelText, string defaultValue, int row)
        {
            grid.RowDefinitions.Add(new RowDefinition());
            grid.Children.Add(AddLabelToGrid(labelText, row, FIRST_COLUMN, true));
            var valueLabel = AddLabelToGrid(defaultValue, row, SECOND_COLUMN);
            grid.Children.Add(valueLabel);
            return valueLabel;
        }

        private static Label AddLabelToGrid(string text, int row, int col, bool isHeader = false)
        {
            Label lbl = new()
            {
                Content = text,
                FontWeight = isHeader ? FontWeights.Bold : FontWeights.Normal,
                FontSize = 14
            };
            SetGrid(lbl, row, col);
            return lbl;
        }

        private static void SetGrid(UIElement element, int row, int col)
        {
            Grid.SetRow(element, row);
            Grid.SetColumn(element, col);
        }

        private async void Connect()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("Attempting to Connect");

                try
                {
                    await telemetry.ConnectAsync(
                        sequence =>
                        {
                            Dispatcher.Invoke(() =>
                            {
                                if (!dataReceived)
                                {
                                    System.Diagnostics.Debug.WriteLine($"Connect and data received frame: {sequence}\n");
                                    dataReceived = true;
                                }
                            });
                        },
                        frame =>
                        {
                            Dispatcher.Invoke(() =>
                            {
                                if (frame.Actor != null)
                                {
                                    UpdateActorData(frame.Actor);

                                    if (frame.Actor.State.TrackedContract != null)
                                    {
                                        contractsWindow.UpdateTrackedContract(frame.Actor.State.TrackedContract);
                                    }
                                }


                                if (frame.Vehicle != null)
                                {
                                    isInShip = true;

                                    if (frame.Vehicle.State == null) return;

                                    var state = frame.Vehicle.State;

                                    if (state.Flight != null)
                                    {
                                        UpdateFlightData(frame.Vehicle.State.Flight);
                                    }
                                }
                                else
                                {
                                    isInShip = false;
                                    SetFlightDataVisibility(false);
                                }
                            });
                        },
                        status =>
                        {
                            Dispatcher.Invoke(() =>
                            {
                                System.Diagnostics.Debug.WriteLine(status);
                            });
                        }, passphrase);
                }
                finally
                {
                    System.Diagnostics.Debug.WriteLine("Done");
                }
            }
            catch (Exception e)
            {
                System.Diagnostics.Debug.WriteLine(e.Message);
            }
        }

        private void UpdateActorData(ActorFrame actorData)
        {
            moneyLabel.Content = actorData.State.UecBalance.ToString("#,##0");
            var actorDataVitals = actorData.Vitals;

            if (actorData.Environment.BreathableAtmosphere)
            {
                Title = startingTitle;
                Background = startingBackground;
            }
            else
            {
                Title = startingTitle + " - Warning Outside Atmosphere";
                Background = Brushes.Red;
            }

            var healthCurrent = GetPercentNumber(actorDataVitals.Health.Current);
            CheckWarningStates(healthCurrent, healthLabel, DEFAULT_WARNING_STATE, defaultLabelColour);
            healthLabel.Content = GetPercentString(healthCurrent);

            var oxygenLevel = GetPercentNumber(actorDataVitals.Oxygen.Current);
            CheckWarningStates(oxygenLevel, oxygenLabel, OXYGEN_WARNING_STATE, defaultLabelColour);
            oxygenLabel.Content = GetPercentString(oxygenLevel);
            
            var hungerCurrent = GetPercentNumber(actorDataVitals.Hunger.Current);
            CheckWarningStates(hungerCurrent, hungerLabel, DEFAULT_WARNING_STATE, defaultLabelColour);
            hungerLabel.Content = GetPercentString(hungerCurrent);

            var thirstCurrent = GetPercentNumber(actorDataVitals.Thirst.Current);
            CheckWarningStates(thirstCurrent, thirstLabel, DEFAULT_WARNING_STATE, defaultLabelColour);
            thirstLabel.Content = GetPercentString(thirstCurrent);
        }

        private string GetPercentString(float value)
        {
            return $"{(int)value:F2}%";
        }

        private float GetPercentNumber(double value)
        {
            value *= value < 1.1 ? 100 : 1;
            return (float)Math.Round(value);
        }

        private void CheckWarningStates(float value, Label label, WarningState state, Brush defaultColour)
        {
            label.Background = value < state.Threshold ? state.Colour : defaultColour;
        }

        private void SetFlightDataVisibility(bool state)
        {
            foreach (Label ui in flightControls)
            {
                ui.FontStyle = state ? FontStyles.Normal : FontStyles.Italic;
            }
        }

        private void UpdateFlightData(VehicleFlight flightData)
        {
            if (isInShip)
            {
                SetFlightDataVisibility(true);
                speedLabel.Content = $"{flightData.Instruments.Speed:F2} m/s";
                cruiseControlLabel.Content = flightData.Settings.IfcsCruiseMode.Active;
                landingGearStateLabel.Content = flightData.State.Gear;
                
                if(flightData.State.Gear == VehicleComponentDeploymentState.Deployed)
                {
                    landingGearStateLabel.Background = Brushes.Yellow;
                }
                else if (flightData.State.Gear == VehicleComponentDeploymentState.Retracted)
                {
                    landingGearStateLabel.Background = Brushes.Green;
                }

                var hydroFuel = GetPercentNumber(flightData.Instruments.HydrogenFuel);
                var quatumFuel = GetPercentNumber(flightData.Instruments.QuantumFuel);

                CheckWarningStates(hydroFuel, fuelLabel, DEFAULT_WARNING_STATE, defaultLabelColour);
                CheckWarningStates(quatumFuel, fuelLabel, DEFAULT_WARNING_STATE, defaultLabelColour);
                fuelLabel.Content = GetPercentString(hydroFuel) + ", " + GetPercentString(quatumFuel);

                var altitude = flightData.Instruments.Altitude;

                altitudeLabel.Background = altitude < MIN_QUANTUM_ALTITUDE ? Brushes.Yellow : Brushes.Green;

                altitudeLabel.Content = altitude > 0 ? altitude.ToString("#,##0") : "N/A";
            }
            else
            {
                SetFlightDataVisibility(false);
            }
        }
    }
}