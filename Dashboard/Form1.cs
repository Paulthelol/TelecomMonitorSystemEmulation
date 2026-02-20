using System;
using System.Data;
using System.Data.SQLite;
using System.Windows.Forms;
using System.IO;
using System.Windows.Forms.DataVisualization.Charting;

namespace Dashboard
{
    public partial class Form1 : Form
    {
        private string _connectionString;
        private string _dbPath;
        public Form1()
        {
            InitializeComponent();
            // baseDir: ...\TelecomMonitorSystemEmulation\Dashboard\bin\Debug\
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;

            // binDir: ...\TelecomMonitorSystemEmulation\Dashboard\bin
            string dashboardDir = Directory.GetParent(baseDir).Parent.FullName;

            // dashDir: ...\TelecomMonitorSystemEmulation\Dashboard
            string solutionDir = Directory.GetParent(dashboardDir).FullName;

            // solutionDir: ...\TelecomMonitorSystemEmulation
            string finalDir = Directory.GetParent(solutionDir).FullName;

            // DB in solution folder
            _dbPath = Path.Combine(finalDir, "telecom_data.db");

            _connectionString = $"Data Source={_dbPath};Version=3;";

            ConfigureChart();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            if (!File.Exists(_dbPath))
            {
                MessageBox.Show($"Database file not found at {_dbPath}");
                return;
            }

            LoadMachineFilter();
            LoadStatusFilter();
            LoadData();
            LoadChart();
        }

        private void btnRefresh_Click(object sender, EventArgs e)
        {
            LoadData();
        }

        private void LoadMachineFilter()
        {
            try
            {
                using (var conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    string sql = "SELECT DISTINCT machineID FROM sensor_log ORDER BY machineID;";

                    using (var cmd = new SQLiteCommand(sql, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        cmbMachine.Items.Clear();
                        cmbMachine.Items.Add("All");

                        while (reader.Read())
                        {
                            cmbMachine.Items.Add(reader.GetString(0));
                        }
                    }
                }

                cmbMachine.SelectedIndex = 0; // "All"
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading machines: " + ex.Message);
            }
        }

        private void LoadStatusFilter()
        {
            cmbStatus.Items.Clear();
            cmbStatus.Items.Add("All");
            cmbStatus.Items.Add("OK");
            cmbStatus.Items.Add("ALERT");
            cmbStatus.SelectedIndex = 0;
        }

        private void cmbMachine_SelectedIndexChanged(object sender, EventArgs e)
        {
            LoadData();
            LoadChart();
        }

        private void cmbStatus_SelectedIndexChanged(object sender, EventArgs e)
        {
            LoadData();
            LoadChart();
        }

        private void LoadData()
        {
            if (!File.Exists(_dbPath))
            {
                return;
            }

            try
            {
                using (var conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();

                    // Base query
                    string sql = "SELECT logID, machineID, timestamp, sensor_type, value, status " +
                                 "FROM sensor_log WHERE 1=1";

                    // Filters
                    if (cmbMachine.SelectedItem != null && cmbMachine.SelectedItem.ToString() != "All")
                    {
                        sql += " AND machineID = @machineID";
                    }

                    if (cmbStatus.SelectedItem != null && cmbStatus.SelectedItem.ToString() != "All")
                    {
                        sql += " AND status = @status";
                    }

                    sql += " ORDER BY timestamp DESC LIMIT 500;";

                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        if (cmbMachine.SelectedItem != null && cmbMachine.SelectedItem.ToString() != "All")
                        {
                            cmd.Parameters.AddWithValue("@machineID", cmbMachine.SelectedItem.ToString());
                        }

                        if (cmbStatus.SelectedItem != null && cmbStatus.SelectedItem.ToString() != "All")
                        {
                            cmd.Parameters.AddWithValue("@status", cmbStatus.SelectedItem.ToString());
                        }

                        using (var adapter = new SQLiteDataAdapter(cmd))
                        {
                            var table = new DataTable();
                            adapter.Fill(table);
                            dataGridView1.DataSource = table;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading data: " + ex.Message);
            }
        }

        private void btnExportCsv_Click(object sender, EventArgs e)
        {
            if (dataGridView1.DataSource == null)
            {
                MessageBox.Show("No data to export.");
                return;
            }

            using (var sfd = new SaveFileDialog())
            {
                sfd.Filter = "CSV files (*.csv)|*.csv";
                sfd.FileName = "sensor_log_export.csv";

                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        using (var writer = new StreamWriter(sfd.FileName))
                        {
                            // Header row
                            for (int i = 0; i < dataGridView1.Columns.Count; i++)
                            {
                                writer.Write(dataGridView1.Columns[i].HeaderText);
                                if (i < dataGridView1.Columns.Count - 1)
                                    writer.Write(",");
                            }
                            writer.WriteLine();

                            // Data rows
                            foreach (DataGridViewRow row in dataGridView1.Rows)
                            {
                                if (row.IsNewRow) continue;

                                for (int i = 0; i < dataGridView1.Columns.Count; i++)
                                {
                                    var cellValue = row.Cells[i].Value?.ToString() ?? "";
                                    cellValue = cellValue.Replace("\"", "\"\"");
                                    if (cellValue.Contains(","))
                                    {
                                        cellValue = $"\"{cellValue}\"";
                                    }

                                    writer.Write(cellValue);

                                    if (i < dataGridView1.Columns.Count - 1)
                                        writer.Write(",");
                                }
                                writer.WriteLine();
                            }
                        }

                        MessageBox.Show("Export completed.");
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Error exporting CSV: " + ex.Message);
                    }
                }
            }
        }

        private void ConfigureChart()
        {
            chartTemperature.Series.Clear();
            chartTemperature.ChartAreas.Clear();

            var area = new ChartArea("MainArea");
            area.AxisX.Title = "Time";
            area.AxisY.Title = "Temperature";
            area.AxisX.LabelStyle.Format = "HH:mm:ss";
            chartTemperature.ChartAreas.Add(area);

            var series = new Series("Temperature");
            series.ChartType = SeriesChartType.Line;
            series.XValueType = ChartValueType.DateTime;
            series.YValueType = ChartValueType.Double;
            chartTemperature.Series.Add(series);
        }

        private void LoadChart()
        {
            var series = chartTemperature.Series["Temperature"];
            series.Points.Clear();

            if (cmbMachine.SelectedItem == null || cmbMachine.SelectedItem.ToString() == "All")
                return;

            string machineId = cmbMachine.SelectedItem.ToString();
            DateTime fromTime = DateTime.Now.AddMinutes(-10);

            try
            {
                using (var conn = new SQLiteConnection(_connectionString))
                {
                    conn.Open();
                    string sql =
                        "SELECT timestamp, value " +
                        "FROM sensor_log " +
                        "WHERE machineID = @machineID " +
                        "  AND sensor_type = 'Temperature' " +
                        "  AND timestamp >= @fromTime " +
                        "ORDER BY timestamp;";

                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@machineID", machineId);
                        cmd.Parameters.AddWithValue("@fromTime", fromTime);

                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                DateTime ts = reader.GetDateTime(0);
                                double val = reader.GetDouble(1);
                                series.Points.AddXY(ts, val);
                            }
                        }
                    }
                }

                // Now adjust Y-axis based on points [web:113][web:120]
                if (series.Points.Count > 0)
                {
                    double minY = series.Points[0].YValues[0];
                    double maxY = series.Points[0].YValues[0];

                    foreach (var p in series.Points)
                    {
                        double v = p.YValues[0];
                        if (v < minY) minY = v;
                        if (v > maxY) maxY = v;
                    }

                    double margin = 10.0;
                    var axisY = chartTemperature.ChartAreas["MainArea"].AxisY;
                    axisY.Minimum = minY - margin;
                    axisY.Maximum = maxY + margin;
                }
                else
                {
                    // If no data, let chart auto-scale
                    var axisY = chartTemperature.ChartAreas["MainArea"].AxisY;
                    axisY.Minimum = double.NaN;
                    axisY.Maximum = double.NaN;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading chart: " + ex.Message);
            }
        }



        private void Form1_Load_1(object sender, EventArgs e)
        {

        }
    }
}
