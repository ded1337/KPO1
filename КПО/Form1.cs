using System;
using System.Data;
using Npgsql; // Используем Npgsql для PostgreSQL
using System.Windows.Forms;
using System.Configuration; // Для доступа к App.config
using System.Linq;

namespace КПО
{
    public partial class Form1 : Form
    {
        private string? connectionString;

        // Подключенный способ - для хранимой процедуры
        private NpgsqlConnection? sqlConnection;
        
        // Отключенный способ - для основных CRUD операций и параметризованного запроса
        private NpgsqlDataAdapter? carsAdapter;
        private NpgsqlDataAdapter? manufacturersAdapter;
        private DataSet? ds; // Основной DataSet для отображения и редактирования
        private BindingSource? carsBindingSource = new BindingSource();
        private BindingSource? manufacturersBindingSource = new BindingSource();

        // Для отчета с параметрами (отключенный способ)
        private NpgsqlDataAdapter? reportAdapter;
        private DataSet? reportDs = new DataSet();
        private BindingSource? reportBindingSource = new BindingSource();

        public Form1()
        {
            InitializeComponent(); // Вызывается из Form1.Designer.cs

            // Получаем строку подключения из App.config
            connectionString = ConfigurationManager.ConnectionStrings["AutosalonDBConnection"]?.ConnectionString;
            if (string.IsNullOrEmpty(connectionString))
            {
                MessageBox.Show("Строка подключения 'AutosalonDBConnection' не найдена в App.config.", "Ошибка конфигурации", MessageBoxButtons.OK, MessageBoxIcon.Error);
                this.Close(); // Закрываем форму, если нет строки подключения
                return;
            }
            sqlConnection = new NpgsqlConnection(connectionString);

            SetupTabControl();
        }

        private void SetupTabControl()
        {
            // tabControl1 теперь доступен, так как он был создан через дизайнер и InitializeComponent был вызван

            // Создаем вкладки
            TabPage tabPageCars = new TabPage("Автомобили");
            TabPage tabPageManufacturers = new TabPage("Производители");
            TabPage tabPageReportParams = new TabPage("Отчет по цене (Парам.)");
            TabPage tabPageReportProc = new TabPage("Отчет по году (ХП)");

            // --- Вкладка "Автомобили" ---
            DataGridView dgvCars = new DataGridView();
            dgvCars.Dock = DockStyle.Fill;
            tabPageCars.Controls.Add(dgvCars);

            // --- Вкладка "Производители" ---
            DataGridView dgvManufacturers = new DataGridView();
            dgvManufacturers.Dock = DockStyle.Fill;
            tabPageManufacturers.Controls.Add(dgvManufacturers);

            // --- Вкладка "Отчет по цене (Парам.)" ---
            DataGridView dgvReportParams = new DataGridView();
            dgvReportParams.Dock = DockStyle.Fill;
            tabPageReportParams.Controls.Add(dgvReportParams);

            // Панель управления для ввода параметров
            Panel panelReportParams = new Panel();
            panelReportParams.Dock = DockStyle.Top;
            Label lblMinPrice = new Label { Text = "Мин. цена:", AutoSize = true, Left = 10, Top = 10 };
            NumericUpDown nudMinPrice = new NumericUpDown { Left = 80, Top = 8, Width = 100, DecimalPlaces = 2, Minimum = 0 };
            Label lblMaxPrice = new Label { Text = "Макс. цена:", AutoSize = true, Left = 190, Top = 10 };
            NumericUpDown nudMaxPrice = new NumericUpDown { Left = 270, Top = 8, Width = 100, DecimalPlaces = 2, Minimum = 0 };
            Button btnRunReportParams = new Button { Text = "Запустить отчет", Left = 380, Top = 5, Width = 100 };
            btnRunReportParams.Click += (s, e) => LoadReportWithParams(nudMinPrice.Value, nudMaxPrice.Value);

            panelReportParams.Controls.AddRange(new Control[] { lblMinPrice, nudMinPrice, lblMaxPrice, nudMaxPrice, btnRunReportParams });
            tabPageReportParams.Controls.Add(panelReportParams);

            // --- Вкладка "Отчет по году (ХП)" ---
            DataGridView dgvReportProc = new DataGridView();
            dgvReportProc.Dock = DockStyle.Fill;
            tabPageReportProc.Controls.Add(dgvReportProc);

            // Панель управления для ввода параметра ХП
            Panel panelReportProc = new Panel();
            panelReportProc.Dock = DockStyle.Top;
            Label lblYear = new Label { Text = "Год выпуска:", AutoSize = true, Left = 10, Top = 10 };
            NumericUpDown nudYear = new NumericUpDown { Left = 100, Top = 8, Width = 100, Minimum = 1900, Maximum = DateTime.Now.Year + 1 };
            nudYear.Value = DateTime.Now.Year; // Установим текущий год по умолчанию
            Button btnRunReportProc = new Button { Text = "Запустить отчет", Left = 210, Top = 5, Width = 100 };
            btnRunReportProc.Click += (s, e) => LoadReportWithStoredProcedure((int)nudYear.Value);

            panelReportProc.Controls.AddRange(new Control[] { lblYear, nudYear, btnRunReportProc });
            tabPageReportProc.Controls.Add(panelReportProc);

            // Добавляем вкладки к tabControl1
            tabControl1.TabPages.AddRange(new TabPage[] { tabPageCars, tabPageManufacturers, tabPageReportParams, tabPageReportProc });

            // Инициализация DataGridViews и загрузка данных
            InitializeDataAdapters();
            LoadData();
            SetupDataBinding(dgvCars, dgvManufacturers, dgvReportParams, dgvReportProc);
            SetupManufacturerComboBox(dgvCars); // Настройка ComboBox для производителя в таблице автомобилей
        }

        private void InitializeDataAdapters()
        {
            if (string.IsNullOrEmpty(connectionString))
            {
                MessageBox.Show("Строка подключения не определена.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            ds = new DataSet();
            // Используем двойные кавычки для имен столбцов/таблиц в PostgreSQL
            string carsSql = "SELECT \"id\", \"model\", \"manufacturer_id\", \"price\", \"year\" FROM \"cars\"";
            string manufacturersSql = "SELECT \"id\", \"name\" FROM \"manufacturers\"";

            carsAdapter = new NpgsqlDataAdapter(carsSql, connectionString);
            manufacturersAdapter = new NpgsqlDataAdapter(manufacturersSql, connectionString);

            if (carsAdapter == null || manufacturersAdapter == null)
            {
                MessageBox.Show("Ошибка при создании DataAdapter.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // NpgsqlCommandBuilder автоматически генерирует команды INSERT, UPDATE, DELETE
            NpgsqlCommandBuilder carsCommandBuilder = new NpgsqlCommandBuilder(carsAdapter);
            NpgsqlCommandBuilder manufacturersCommandBuilder = new NpgsqlCommandBuilder(manufacturersAdapter);

            // Заполняем DataSet
            manufacturersAdapter.Fill(ds, "Manufacturers");
            carsAdapter.Fill(ds, "Cars");

            // Устанавливаем связи между таблицами в DataSet (для отображения имени производителя)
            if (ds.Tables.Contains("Manufacturers") && ds.Tables.Contains("Cars"))
            {
                DataColumn? parentCol = ds.Tables["Manufacturers"].Columns["id"];
                DataColumn? childCol = ds.Tables["Cars"].Columns["manufacturer_id"];
                if (parentCol != null && childCol != null)
                {
                    DataRelation relation = new DataRelation("ManufacturerCarRelation", parentCol, childCol);
                    ds.Relations.Add(relation);
                }
            }

            // Привязка адаптеров к BindingSource
            if (ds != null)
            {
                carsBindingSource!.DataSource = ds;
                carsBindingSource!.DataMember = "Cars";
                manufacturersBindingSource!.DataSource = ds;
                manufacturersBindingSource!.DataMember = "Manufacturers";
            }

            // Для отчета
            reportAdapter = new NpgsqlDataAdapter(); // Будет настраиваться при вызове отчета
        }

        private void LoadData()
        {
            // Данные уже загружены в InitializeDataAdapters
        }

        private void SetupDataBinding(DataGridView dgvCars, DataGridView dgvManufacturers, DataGridView dgvReportParams, DataGridView dgvReportProc)
        {
            // Привязка таблицы автомобилей
            dgvCars.AutoGenerateColumns = false; // Важно для настройки столбцов вручную
            dgvCars.DataSource = carsBindingSource;

            // Настройка столбцов для dgvCars (пример)
            dgvCars.Columns.Clear();
            dgvCars.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", DataPropertyName = "id", HeaderText = "ID", ReadOnly = true });
            dgvCars.Columns.Add(new DataGridViewTextBoxColumn { Name = "Model", DataPropertyName = "model", HeaderText = "Модель" });
            dgvCars.Columns.Add(new DataGridViewTextBoxColumn { Name = "ManufacturerId", DataPropertyName = "manufacturer_id", HeaderText = "ID Произв.", Visible = false }); // Скрыто, если используется ComboBox
            dgvCars.Columns.Add(new DataGridViewTextBoxColumn { Name = "ManufacturerName", HeaderText = "Производитель", ReadOnly = true }); // Для отображения, не редактируемый
            dgvCars.Columns.Add(new DataGridViewTextBoxColumn { Name = "Price", DataPropertyName = "price", HeaderText = "Цена" });
            dgvCars.Columns.Add(new DataGridViewTextBoxColumn { Name = "Year", DataPropertyName = "year", HeaderText = "Год" });

            // Привязка таблицы производителей
            dgvManufacturers.AutoGenerateColumns = false;
            dgvManufacturers.DataSource = manufacturersBindingSource;

            dgvManufacturers.Columns.Clear();
            dgvManufacturers.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", DataPropertyName = "id", HeaderText = "ID", ReadOnly = true });
            dgvManufacturers.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", DataPropertyName = "name", HeaderText = "Название" });

            // Привязка отчета с параметрами
            dgvReportParams.AutoGenerateColumns = false;
            dgvReportParams.DataSource = reportBindingSource;
            dgvReportParams.Columns.Clear();
            dgvReportParams.Columns.Add(new DataGridViewTextBoxColumn { Name = "CarId", DataPropertyName = "id", HeaderText = "ID" });
            dgvReportParams.Columns.Add(new DataGridViewTextBoxColumn { Name = "CarModel", DataPropertyName = "model", HeaderText = "Модель" });
            dgvReportParams.Columns.Add(new DataGridViewTextBoxColumn { Name = "ManufacturerName", DataPropertyName = "manufacturer_name", HeaderText = "Производитель" });
            dgvReportParams.Columns.Add(new DataGridViewTextBoxColumn { Name = "CarPrice", DataPropertyName = "price", HeaderText = "Цена" });
            dgvReportParams.Columns.Add(new DataGridViewTextBoxColumn { Name = "CarYear", DataPropertyName = "year", HeaderText = "Год" });

            // Привязка отчета с хранимой процедурой
            dgvReportProc.AutoGenerateColumns = false;
            dgvReportProc.DataSource = null; // Используем прямую привязку к DataTable
            dgvReportProc.Columns.Clear();
            dgvReportProc.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProcCarId", HeaderText = "ID" });
            dgvReportProc.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProcCarModel", HeaderText = "Модель" });
            dgvReportProc.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProcManufacturerName", HeaderText = "Производитель" });
            dgvReportProc.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProcPrice", HeaderText = "Цена" });
            dgvReportProc.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProcYear", HeaderText = "Год" });
        }

        private void SetupManufacturerComboBox(DataGridView dgvCars)
        {
            // Найдем столбец с именем "ManufacturerName" (или как вы его назвали)
            DataGridViewTextBoxColumn? existingCol = dgvCars.Columns["ManufacturerName"] as DataGridViewTextBoxColumn;
            if (existingCol != null)
            {
                // Заменим его на ComboBox
                int index = dgvCars.Columns.IndexOf(existingCol);
                dgvCars.Columns.RemoveAt(index);

                DataGridViewComboBoxColumn comboCol = new DataGridViewComboBoxColumn();
                comboCol.Name = "ManufacturerName";
                comboCol.HeaderText = "Производитель";
                comboCol.DataSource = manufacturersBindingSource; // Источник данных для ComboBox
                comboCol.ValueMember = "id"; // Значение, которое будет присвоено manufacturer_id
                comboCol.DisplayMember = "name"; // Отображаемое значение в ComboBox
                comboCol.DataPropertyName = "manufacturer_id"; // Привязка к полю manufacturer_id в таблице Cars

                dgvCars.Columns.Insert(index, comboCol);
            }
        }

        private void LoadReportWithParams(decimal minPrice, decimal maxPrice)
        {
            if (reportDs == null || reportAdapter == null || string.IsNullOrEmpty(connectionString))
            {
                MessageBox.Show("Ошибка при загрузке отчета: не все компоненты инициализированы.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                // Очищаем предыдущий результат
                reportDs.Clear();

                // Настройка адаптера для отчета
                string reportSql = @"SELECT c.""id"", c.""model"", m.""name"" AS ""manufacturer_name"", c.""price"", c.""year""
                                   FROM ""cars"" c
                                   JOIN ""manufacturers"" m ON c.""manufacturer_id"" = m.""id""
                                   WHERE c.""price"" >= @MinPrice AND c.""price"" <= @MaxPrice
                                   ORDER BY c.""price""";
                reportAdapter.SelectCommand = new NpgsqlCommand(reportSql, new NpgsqlConnection(connectionString));
                reportAdapter.SelectCommand!.Parameters.AddWithValue("@MinPrice", minPrice);
                reportAdapter.SelectCommand!.Parameters.AddWithValue("@MaxPrice", maxPrice);

                // Заполняем DataSet для отчета (отключенный способ)
                reportAdapter.Fill(reportDs, "ReportParams");

                // Привязываем результат к BindingSource
                reportBindingSource!.DataSource = reportDs;
                reportBindingSource!.DataMember = "ReportParams";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при загрузке отчета с параметрами: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadReportWithStoredProcedure(int year)
        {
            if (sqlConnection == null)
            {
                MessageBox.Show("Ошибка при загрузке отчета: соединение с БД не установлено.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                // Используем подключенный способ (NpgsqlDataReader) для демонстрации
                // Очищаем предыдущий результат
                DataTable procResultTable = new DataTable();
                procResultTable.Columns.Add("id", typeof(int));
                procResultTable.Columns.Add("model", typeof(string));
                procResultTable.Columns.Add("manufacturer_name", typeof(string));
                procResultTable.Columns.Add("price", typeof(decimal));
                procResultTable.Columns.Add("year", typeof(int));

                sqlConnection.Open();
                using (NpgsqlCommand cmd = new NpgsqlCommand("get_cars_by_year", sqlConnection))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("p_year", year); // Именованный параметр для PostgreSQL

                    using (NpgsqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            procResultTable.Rows.Add(reader["id"], reader["model"], reader["manufacturer_name"], reader["price"], reader["year"]);
                        }
                    }
                }
                sqlConnection.Close();

                // Привязываем результат к DataGridView напрямую
                // Найдем DataGridView на вкладке "Отчет по году (ХП)" (четвертая вкладка, индекс 3)
                TabPage tabPage = tabControl1.TabPages[3];
                DataGridView? dgvReportProc = tabPage.Controls.OfType<DataGridView>().FirstOrDefault();
                if (dgvReportProc != null)
                {
                    dgvReportProc.DataSource = procResultTable;
                }
            }
            catch (Exception ex)
            {
                sqlConnection.Close(); // Убедимся, что соединение закрыто при ошибке
                MessageBox.Show($"Ошибка при загрузке отчета из хранимой процедуры: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // --- Основные CRUD операции ---
        // Добавьте кнопки на формы или используйте встроенные возможности DataGridView для сохранения изменений
        // Пример сохранения изменений в DataGridView
        private void SaveChanges()
        {
            if (ds == null || carsAdapter == null || manufacturersAdapter == null)
            {
                MessageBox.Show("Ошибка при сохранении: не все компоненты инициализированы.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                // Проверки перед сохранением (например, обязательные поля)
                foreach (DataRow row in ds.Tables["Cars"]!.Rows)
                {
                    if (row.RowState == DataRowState.Added || row.RowState == DataRowState.Modified)
                    {
                        if (string.IsNullOrWhiteSpace(row["model"]?.ToString()))
                        {
                            MessageBox.Show("Модель автомобиля обязательна для заполнения.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return; // Прерываем сохранение
                        }
                        if (row["manufacturer_id"] == DBNull.Value || Convert.IsDBNull(row["manufacturer_id"]) || Convert.ToInt32(row["manufacturer_id"]) <= 0)
                        {
                            MessageBox.Show("Необходимо выбрать производителя.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return; // Прерываем сохранение
                        }
                        // Добавьте другие проверки при необходимости
                    }
                }

                foreach (DataRow row in ds.Tables["Manufacturers"]!.Rows)
                {
                    if (row.RowState == DataRowState.Added || row.RowState == DataRowState.Modified)
                    {
                        if (string.IsNullOrWhiteSpace(row["name"]?.ToString()))
                        {
                            MessageBox.Show("Название производителя обязательно для заполнения.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return; // Прерываем сохранение
                        }
                        // Проверка на дубликат (простая проверка в текущем DataSet)
                        string newName = row["name"]?.ToString() ?? "";
                        if (ds.Tables["Manufacturers"]!.Select($"name = '{newName}' AND id <> {row["id", DataRowVersion.Original]}").Length > 0)
                        {
                            MessageBox.Show("Производитель с таким названием уже существует.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return; // Прерываем сохранение
                        }
                    }
                }


                // Обновляем базу данных
                manufacturersAdapter.Update(ds, "Manufacturers"); // Сначала обновляем родительскую таблицу
                carsAdapter.Update(ds, "Cars"); // Затем дочернюю

                MessageBox.Show("Изменения сохранены успешно.", "Успех", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при сохранении изменений: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Пример кнопки "Сохранить" на форме (добавьте в дизайнере или коде)
        private void AddSaveButton()
        {
            Button btnSave = new Button();
            btnSave.Text = "Сохранить изменения";
            btnSave.Click += (s, e) => SaveChanges();
            this.Controls.Add(btnSave);
            btnSave.Location = new System.Drawing.Point(10, 10); // Пример размещения
        }

        // ВАЖНО: Метод Dispose НЕ переопределяется здесь, он находится в Form1.Designer.cs
        // и вызывает InitializeComponent. Добавление его сюда вызовет ошибку.
    }
}