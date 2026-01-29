using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;

namespace ANDGatePerceptron
{
    public partial class Form1 : Form
    {
        List<Panel> panelList;
        private Dictionary<Panel, System.Windows.Forms.Timer> panelTimers = new Dictionary<Panel, System.Windows.Forms.Timer>();

        // Empty dictionary - system will learn patterns from training
        private Dictionary<int, string> digitPatterns = new Dictionary<int, string>();
        
        // Store learned weights for each digit (0-9)
        // Each digit has 15 weights (one per pixel) + 1 bias
        private Dictionary<int, double[]> learnedWeights = new Dictionary<int, double[]>();
        private Dictionary<int, double> learnedBiases = new Dictionary<int, double>();
        
        // Training data storage
        private List<TrainingExample> trainingData = new List<TrainingExample>();

        // Training mode flag
        private bool isTrainingMode = false;

        // Training example class
        private class TrainingExample
        {
            public int[] Pattern { get; set; }  // 15 pixels (0 or 1)
            public int Label { get; set; }      // Digit 0-9
        }

        public Form1()
        {
            InitializeComponent();

            checkedListBoxDigits.Items.AddRange(new object[] {
                "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" });
            checkedListBoxDigits.CheckOnClick = true;
            checkedListBoxDigits.ItemCheck += checkedListBoxDigits_ItemCheck;

            panelList = new List<Panel>
            {
                panel1, panel2, panel3,
                panel4, panel5, panel6,
                panel7, panel8, panel9,
                panel10, panel11, panel12,
                panel13, panel14, panel15
            };

            foreach (Panel panel in panelList)
            {
                panel.Tag = panelList.IndexOf(panel);
                panel.MouseEnter += Panel_MouseEnter;
                panel.Click += Panel_Click;  // Add click to toggle pixel
            }
        }

        private void Panel_Click(object sender, EventArgs e)
        {
            Panel panel = sender as Panel;
            if (panel != null)
            {
                // Toggle between black (1) and white (0)
                panel.BackColor = panel.BackColor == Color.Black ? Color.White : Color.Black;
            }
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            textBoxBias.Text = "0.0";
            textBoxLearningRate.Text = "0.1";
            listBoxOutput.Items.Clear();
            listBoxOutput.Items.Add("Welcome! Start by training the system:");
            listBoxOutput.Items.Add("1. Click 'Training Mode'");
            listBoxOutput.Items.Add("2. Draw a digit and label it");
            listBoxOutput.Items.Add("3. Repeat for multiple digits");

            foreach (var panel in panelList)
            {
                panel.BackColor = Color.White;
            }
        }

        private void Panel_Click(object sender, EventArgs e)
        {
            Panel panel = sender as Panel;
            if (panel != null)
            {
                // Toggle between black (1) and white (0)
                panel.BackColor = panel.BackColor == Color.Black ? Color.White : Color.Black;
            }
        }

        private void Panel_MouseEnter(object sender, EventArgs e)
        {
            Panel panel = sender as Panel;

            if (panel != null && panel.BackColor == Color.Black)
            {
                StartHoverFade(panel);
            }
        }

        private void StartHoverFade(Panel panel)
        {
            if (panelTimers.ContainsKey(panel))
            {
                panelTimers[panel].Stop();
                panelTimers[panel].Dispose();
                panelTimers.Remove(panel);
            }

            int step = 0;
            System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
            timer.Interval = 50;

            timer.Tick += (s, e) =>
            {
                step++;

                if (step <= 10)
                {
                    int value = 255 * step / 10;
                    panel.BackColor = Color.FromArgb(value, value, value);
                }
                else if (step <= 20)
                {
                    int value = 255 - (255 * (step - 10) / 10);
                    panel.BackColor = Color.FromArgb(value, value, value);
                }
                else
                {
                    timer.Stop();
                    timer.Dispose();
                    panelTimers.Remove(panel);
                    panel.BackColor = Color.Black;
                }
            };

            panelTimers[panel] = timer;
            timer.Start();
        }

        private void checkedListBoxDigits_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            this.BeginInvoke((MethodInvoker)(() =>
            {
                foreach (int index in checkedListBoxDigits.CheckedIndices)
                {
                    if (index != e.Index)
                        checkedListBoxDigits.SetItemChecked(index, false);
                }

                if (e.NewValue == CheckState.Checked)
                {
                    int selectedDigit = int.Parse(checkedListBoxDigits.Items[e.Index].ToString());
                    
                    if (isTrainingMode)
                    {
                        // Training mode: add current pattern as training example
                        TrainDigit(selectedDigit);
                    }
                    else
                    {
                        // Display mode: show learned pattern if exists
                        if (digitPatterns.TryGetValue(selectedDigit, out string pattern))
                        {
                            DisplayDigitPattern(pattern);
                        }
                    }
                }
            }));
        }

        private void DisplayDigitPattern(string pattern)
        {
            for (int i = 0; i < panelList.Count; i++)
            {
                if (i < pattern.Length)
                {
                    panelList[i].BackColor = pattern[i] == '1' ? Color.Black : Color.White;
                }
            }
        }

        private void TrainDigit(int digit)
        {
            listBoxOutput.Items.Clear();

            // Get current pattern from panels
            int[] pattern = GetCurrentPattern();
            
            // Add to training data
            trainingData.Add(new TrainingExample { Pattern = pattern, Label = digit });
            digitPatterns[digit] = PatternToString(pattern);
            
            listBoxOutput.Items.Add($"✓ Added training example for digit {digit}");
            listBoxOutput.Items.Add($"Total training examples: {trainingData.Count}");
            
            // Train perceptron for this digit
            TrainPerceptron(digit);
        }

        private void TrainPerceptron(int targetDigit)
        {
            double learningRate;
            if (!double.TryParse(textBoxLearningRate.Text, out learningRate) || learningRate <= 0)
            {
                learningRate = 0.1;
                textBoxLearningRate.Text = "0.1";
                listBoxOutput.Items.Add("⚠ Invalid learning rate. Using 0.1");
            }

            // Initialize weights if not exists
            if (!learnedWeights.ContainsKey(targetDigit))
            {
                learnedWeights[targetDigit] = new double[15];
                for (int i = 0; i < 15; i++)
                    learnedWeights[targetDigit][i] = (new Random().NextDouble() - 0.5) * 0.1;
                learnedBiases[targetDigit] = 0.0;
            }

            int epochs = 100;
            
            for (int epoch = 0; epoch < epochs; epoch++)
            {
                foreach (var example in trainingData)
                {
                    // Calculate output
                    double sum = learnedBiases[targetDigit];
                    for (int i = 0; i < 15; i++)
                    {
                        sum += example.Pattern[i] * learnedWeights[targetDigit][i];
                    }
                    
                    // Activation function (step function)
                    int prediction = sum >= 0.0 ? 1 : 0;
                    
                    // Expected output (1 if this digit, 0 otherwise)
                    int expected = example.Label == targetDigit ? 1 : 0;
                    int error = expected - prediction;
                    
                    // Update weights
                    if (error != 0)
                    {
                        for (int i = 0; i < 15; i++)
                        {
                            learnedWeights[targetDigit][i] += learningRate * error * example.Pattern[i];
                        }
                        learnedBiases[targetDigit] += learningRate * error;
                    }
                }
            }
            
            listBoxOutput.Items.Add($"✓ Trained perceptron for digit {targetDigit}");
            textBoxBias.Text = learnedBiases[targetDigit].ToString("0.###");
        }

        private int RecognizePattern()
        {
            int[] pattern = GetCurrentPattern();
            
            if (learnedWeights.Count == 0)
            {
                listBoxOutput.Items.Clear();
                listBoxOutput.Items.Add("⚠ No trained digits yet!");
                listBoxOutput.Items.Add("Please train the system first.");
                return -1;
            }
            
            int bestDigit = -1;
            double bestScore = double.MinValue;
            
            foreach (var digit in learnedWeights.Keys)
            {
                double sum = learnedBiases[digit];
                for (int i = 0; i < 15; i++)
                {
                    sum += pattern[i] * learnedWeights[digit][i];
                }
                
                if (sum > bestScore)
                {
                    bestScore = sum;
                    bestDigit = digit;
                }
            }
            
            listBoxOutput.Items.Clear();
            listBoxOutput.Items.Add($"Recognized Digit: {bestDigit}");
            listBoxOutput.Items.Add($"Confidence Score: {bestScore:0.###}");
            
            return bestDigit;
        }
        
        private int[] GetCurrentPattern()
        {
            int[] pattern = new int[15];
            for (int i = 0; i < panelList.Count; i++)
            {
                pattern[i] = panelList[i].BackColor == Color.Black ? 1 : 0;
            }
            return pattern;
        }
        
        private string PatternToString(int[] pattern)
        {
            return string.Join("", pattern);
        }

        private string GetDigitFromPattern(string pattern)
        {
            foreach (var pair in digitPatterns)
            {
                if (pair.Value == pattern)
                    return pair.Key.ToString();
            }
            return "Unrecognized Pattern";
        }

        private void buttonTrainMode_Click(object sender, EventArgs e)
        {
            isTrainingMode = !isTrainingMode;
            Button btn = sender as Button;
            
            if (isTrainingMode)
            {
                btn.Text = "Training Mode ✓";
                btn.BackColor = Color.LightGreen;
                listBoxOutput.Items.Clear();
                listBoxOutput.Items.Add("Training Mode Active");
                listBoxOutput.Items.Add("1. Draw a digit on the grid");
                listBoxOutput.Items.Add("2. Select digit (0-9) to label it");
            }
            else
            {
                btn.Text = "Training Mode";
                btn.BackColor = SystemColors.Control;
                listBoxOutput.Items.Clear();
                listBoxOutput.Items.Add("Training Mode Deactivated");
            }
        }

        private void buttonRecognize_Click(object sender, EventArgs e)
        {
            RecognizePattern();
        }

        private void buttonClear_Click(object sender, EventArgs e)
        {
            foreach (Panel panel in panelList)
            {
                panel.BackColor = Color.White;
            }
            listBoxOutput.Items.Clear();
            listBoxOutput.Items.Add("Grid cleared");
        }
    }
}
