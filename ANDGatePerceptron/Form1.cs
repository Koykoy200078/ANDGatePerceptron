using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;

namespace ANDGatePerceptron
{
    public partial class Form1 : Form
    {
        private List<Panel> panelList = new List<Panel>();
        private Dictionary<Panel, System.Windows.Forms.Timer> panelTimers = new Dictionary<Panel, System.Windows.Forms.Timer>();
        private object timerLock = new object();

        // Empty dictionary - system will learn patterns from training
        private Dictionary<int, string> digitPatterns = new Dictionary<int, string>();

        // Store learned weights for each digit (0-9)
        // Each digit has 15 weights (one per pixel) + 1 bias
        private Dictionary<int, double[]> learnedWeights = new Dictionary<int, double[]>();
        private Dictionary<int, double> learnedBiases = new Dictionary<int, double>();
        private Dictionary<int, double[]> momentum = new Dictionary<int, double[]>();

        // Training data storage
        private List<TrainingExample> trainingData = new List<TrainingExample>();

        // Training mode flag
        private bool isTrainingMode = false;

        // Random instance for better initialization
        private Random random = new Random();

        // Training example class
        private class TrainingExample
        {
            public required int[] Pattern { get; set; }  // 15 pixels (0 or 1)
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

        private void Panel_Click(object? sender, EventArgs e)
        {
            Panel? panel = sender as Panel;
            if (panel != null)
            {
                // Stop any active timer for this panel first to prevent race condition
                lock (timerLock)
                {
                    if (panelTimers.ContainsKey(panel))
                    {
                        panelTimers[panel].Stop();
                        panelTimers[panel].Dispose();
                        panelTimers.Remove(panel);
                    }
                }
                
                // Toggle between black (1) and white (0)
                panel.BackColor = panel.BackColor == Color.Black ? Color.White : Color.Black;
            }
        }

        private void Form1_Load(object? sender, EventArgs e)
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

        private void Panel_MouseEnter(object? sender, EventArgs e)
        {
            Panel? panel = sender as Panel;

            if (panel != null && panel.BackColor == Color.Black)
            {
                StartHoverFade(panel);
            }
        }

        private void StartHoverFade(Panel panel)
        {
            lock (timerLock)
            {
                if (panelTimers.ContainsKey(panel))
                {
                    panelTimers[panel].Stop();
                    panelTimers[panel].Dispose();
                    panelTimers.Remove(panel);
                }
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
                    lock (timerLock)
                    {
                        panelTimers.Remove(panel);
                    }
                    panel.BackColor = Color.Black;
                }
            };

            lock (timerLock)
            {
                panelTimers[panel] = timer;
            }
            timer.Start();
        }

        private void checkedListBoxDigits_ItemCheck(object? sender, ItemCheckEventArgs e)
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
                    var item = checkedListBoxDigits.Items[e.Index]?.ToString();
                    if (item != null && int.TryParse(item, out int selectedDigit))
                    {
                        if (isTrainingMode)
                        {
                            // Training mode: add current pattern as training example
                            TrainDigit(selectedDigit);
                        }
                        else
                        {
                            // Display mode: show learned pattern if exists
                            if (digitPatterns.TryGetValue(selectedDigit, out string? pattern))
                            {
                                DisplayDigitPattern(pattern);
                            }
                        }
                    }
                }
            }));
        }

        private void DisplayDigitPattern(string pattern)
        {
            // Ensure pattern length matches panel count
            int minLength = Math.Min(panelList.Count, pattern.Length);
            
            for (int i = 0; i < panelList.Count; i++)
            {
                if (i < minLength)
                {
                    panelList[i].BackColor = pattern[i] == '1' ? Color.Black : Color.White;
                }
                else
                {
                    // Clear remaining panels if pattern is shorter
                    panelList[i].BackColor = Color.White;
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
            if (!double.TryParse(textBoxLearningRate.Text, out learningRate) || learningRate <= 0 || learningRate > 10 || double.IsNaN(learningRate) || double.IsInfinity(learningRate))
            {
                learningRate = 0.1;
                textBoxLearningRate.Text = "0.1";
                listBoxOutput.Items.Add("⚠ Invalid learning rate. Using 0.1");
            }

            // Initialize weights if not exists (Xavier/He initialization)
            if (!learnedWeights.ContainsKey(targetDigit))
            {
                learnedWeights[targetDigit] = new double[15];
                momentum[targetDigit] = new double[15];
                double scale = Math.Sqrt(2.0 / 15.0); // He initialization
                for (int i = 0; i < 15; i++)
                {
                    learnedWeights[targetDigit][i] = (random.NextDouble() - 0.5) * 2 * scale;
                    momentum[targetDigit][i] = 0.0;
                }
                
                // Read initial bias from textbox
                double initialBias;
                if (!double.TryParse(textBoxBias.Text, out initialBias))
                {
                    initialBias = 0.0;
                }
                learnedBiases[targetDigit] = initialBias;
            }

            int epochs = 500; // Increased from 100 for better convergence
            double momentumFactor = 0.9;
            double initialLR = learningRate;

            // Training with learning rate decay and momentum
            for (int epoch = 0; epoch < epochs; epoch++)
            {
                // Learning rate decay
                learningRate = initialLR / (1.0 + epoch * 0.001);

                // Shuffle training data for better convergence
                var shuffled = trainingData.OrderBy(x => random.Next()).ToList();

                int errors = 0;
                foreach (var example in shuffled)
                {
                    // Calculate output using sigmoid activation
                    double sum = learnedBiases[targetDigit];
                    for (int i = 0; i < 15; i++)
                    {
                        sum += example.Pattern[i] * learnedWeights[targetDigit][i];
                    }

                    // Sigmoid activation for smoother learning
                    double output = 1.0 / (1.0 + Math.Exp(-sum));

                    // Expected output (1 if this digit, 0 otherwise)
                    double expected = example.Label == targetDigit ? 1.0 : 0.0;
                    double error = expected - output;

                    if (Math.Abs(error) > 0.01) // Only update if significant error
                    {
                        errors++;
                        // Gradient descent with momentum
                        for (int i = 0; i < 15; i++)
                        {
                            double delta = learningRate * error * output * (1 - output) * example.Pattern[i];
                            momentum[targetDigit][i] = momentumFactor * momentum[targetDigit][i] + delta;
                            learnedWeights[targetDigit][i] += momentum[targetDigit][i];
                        }
                        learnedBiases[targetDigit] += learningRate * error * output * (1 - output);
                    }
                }

                // Early stopping if converged
                if (errors == 0 && epoch > 50)
                    break;
            }

            listBoxOutput.Items.Add($"✓ Trained perceptron for digit {targetDigit}");
            listBoxOutput.Items.Add($"Bias: {learnedBiases[targetDigit]:0.####}");
            listBoxOutput.Items.Add($"Weights (15): [{string.Join(", ", learnedWeights[targetDigit].Select(w => w.ToString("0.##")))}]");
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
            Dictionary<int, double> scores = new Dictionary<int, double>();

            foreach (var digit in learnedWeights.Keys)
            {
                double sum = learnedBiases[digit];
                for (int i = 0; i < 15; i++)
                {
                    sum += pattern[i] * learnedWeights[digit][i];
                }

                // Use sigmoid activation for better probability estimates
                double score = 1.0 / (1.0 + Math.Exp(-sum));
                scores[digit] = score;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestDigit = digit;
                }
            }

            listBoxOutput.Items.Clear();
            listBoxOutput.Items.Add($"✅ Recognized Digit: {bestDigit}");
            listBoxOutput.Items.Add($"Confidence: {(bestScore * 100):0.0}%");
            listBoxOutput.Items.Add($"Bias: {learnedBiases[bestDigit]:0.####}");
            listBoxOutput.Items.Add("");
            listBoxOutput.Items.Add("All Scores:");

            // Show top 3 predictions
            var topScores = scores.OrderByDescending(x => x.Value).Take(3);
            foreach (var score in topScores)
            {
                listBoxOutput.Items.Add($"  {score.Key}: {(score.Value * 100):0.0}%");
            }

            return bestDigit;
        }

        private int[] GetCurrentPattern()
        {
            int[] pattern = new int[15];
            int count = Math.Min(15, panelList.Count);
            for (int i = 0; i < count; i++)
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

        private void buttonTrainMode_Click(object? sender, EventArgs e)
        {
            isTrainingMode = !isTrainingMode;
            Button? btn = sender as Button;

            if (btn != null)
            {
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
        }

        private void buttonRecognize_Click(object? sender, EventArgs e)
        {
            RecognizePattern();
        }

        private void buttonClear_Click(object? sender, EventArgs e)
        {
            // Stop all running timers first
            foreach (var timerPair in panelTimers.ToList())
            {
                timerPair.Value.Stop();
                timerPair.Value.Dispose();
            }
            panelTimers.Clear();
            
            // Clear all panels to white
            foreach (Panel panel in panelList)
            {
                panel.BackColor = Color.White;
            }
            
            // If Ctrl is held, also clear all training data
            if (Control.ModifierKeys == Keys.Control)
            {
                learnedWeights.Clear();
                learnedBiases.Clear();
                momentum.Clear();
                trainingData.Clear();
                digitPatterns.Clear();
                
                listBoxOutput.Items.Clear();
                listBoxOutput.Items.Add("✓ Grid AND all training data cleared!");
                listBoxOutput.Items.Add("You can now retrain from scratch.");
            }
            else
            {
                listBoxOutput.Items.Clear();
                listBoxOutput.Items.Add("Grid cleared");
                listBoxOutput.Items.Add("Tip: Hold Ctrl+Click to reset training");
            }
        }

        private void textBoxBias_TextChanged(object? sender, EventArgs e)
        {

        }

        private void buttonGenerateReport_Click_Event(object? sender, EventArgs e)
        {
            listBoxOutput.Items.Clear();
            
            if (learnedWeights.Count == 0)
            {
                listBoxOutput.Items.Add("⚠ No weights yet - train some digits first!");
                return;
            }
            
            listBoxOutput.Items.Add("=== LEARNED WEIGHTS REPORT ===");
            listBoxOutput.Items.Add($"Total Digits Trained: {learnedWeights.Count}");
            listBoxOutput.Items.Add($"Training Examples: {trainingData.Count}");
            listBoxOutput.Items.Add("");
            
            foreach (var digit in learnedWeights.Keys.OrderBy(k => k))
            {
                listBoxOutput.Items.Add($"--- Digit {digit} ---");
                listBoxOutput.Items.Add($"Bias: {learnedBiases[digit]:0.#####}");
                listBoxOutput.Items.Add("Weights:");
                
                // Display weights in 3x5 grid format
                for (int row = 0; row < 5; row++)
                {
                    string rowWeights = "  ";
                    for (int col = 0; col < 3; col++)
                    {
                        int index = row * 3 + col;
                        rowWeights += $"{learnedWeights[digit][index],7:0.###} ";
                    }
                    listBoxOutput.Items.Add(rowWeights);
                }
                listBoxOutput.Items.Add("");
            }
        }
    }
}
