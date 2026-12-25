using HMS.Data;
using HMS.Models;
using HMS.Services;
using System.Globalization;

namespace HMS.Forms.Dialogs;

public class PharmacyDispenseDialog : ScaledForm
{
    private readonly Prescription prescription;
    private readonly List<PrescriptionItem> items;

    private readonly DataGridView grid = new();
    private readonly Label lblTotal = new();

    public Dictionary<int, decimal> UnitPrices { get; private set; } = new();

    public decimal TotalAmount { get; private set; }

    public PharmacyDispenseDialog(
        Prescription prescription,
        List<PrescriptionItem> items)
    {
        this.prescription = prescription;
        this.items = items;

        Text = "Dispense Prescription";

        Size = new Size(850, 510);
        MinimumSize = new Size(850, 510);
        MaximumSize = new Size(850, 510);

        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        BackColor = UIHelper.White;
        Font = new Font("Segoe UI", 9);

        BuildInterface();
        LoadItems();
    }

    private void BuildInterface()
    {
        TableLayoutPanel root = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20),
            ColumnCount = 1,
            RowCount = 4
        };

        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 65));

        Label lblInformation = new()
        {
            Text = $"Patient: {prescription.PatientName}    " +
                   $"Prescription: #{prescription.PrescriptionId}\n" +
                   "Enter the price per unit for every medication.",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 10, FontStyle.Bold),
            ForeColor = UIHelper.TextDark,
            TextAlign = ContentAlignment.MiddleLeft
        };

        ConfigureGrid();

        lblTotal.Text = "Total medication cost: 0.00";
        lblTotal.Dock = DockStyle.Fill;
        lblTotal.TextAlign = ContentAlignment.MiddleRight;
        lblTotal.Font = new Font("Segoe UI", 12, FontStyle.Bold);
        lblTotal.ForeColor = UIHelper.Primary;

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 10, 0, 0)
        };

        Button btnDispense = CreateButton(
            "Confirm Dispensing",
            Color.FromArgb(5, 150, 105),
            155
        );

        Button btnCancel = CreateButton(
            "Cancel",
            Color.FromArgb(243, 244, 246),
            100,
            UIHelper.TextDark
        );

        btnDispense.Click += (_, _) => ConfirmDispensing();

        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        buttons.Controls.Add(btnDispense);
        buttons.Controls.Add(btnCancel);

        root.Controls.Add(lblInformation, 0, 0);
        root.Controls.Add(grid, 0, 1);
        root.Controls.Add(lblTotal, 0, 2);
        root.Controls.Add(buttons, 0, 3);

        Controls.Add(root);

        AcceptButton = btnDispense;
        CancelButton = btnCancel;
    }

    private void ConfigureGrid()
    {
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = false;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;

        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;

        grid.AutoGenerateColumns = false;
        grid.AutoSizeColumnsMode =
            DataGridViewAutoSizeColumnsMode.Fill;

        grid.RowHeadersVisible = false;
        grid.BackgroundColor = UIHelper.White;
        grid.BorderStyle = BorderStyle.None;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersHeight = 42;
        grid.RowTemplate.Height = 38;

        grid.ColumnHeadersDefaultCellStyle.BackColor =
            Color.FromArgb(243, 246, 250);

        grid.ColumnHeadersDefaultCellStyle.ForeColor =
            UIHelper.TextDark;

        grid.ColumnHeadersDefaultCellStyle.Font =
            new Font("Segoe UI", 9, FontStyle.Bold);

        AddReadOnlyColumn(
            nameof(PrescriptionItem.MedicationName),
            "Medication",
            25
        );

        AddReadOnlyColumn(
            nameof(PrescriptionItem.Dosage),
            "Dosage",
            15
        );

        AddReadOnlyColumn(
            nameof(PrescriptionItem.Frequency),
            "Frequency",
            18
        );

        AddReadOnlyColumn(
            nameof(PrescriptionItem.Quantity),
            "Quantity",
            12
        );

        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "UnitPrice",
            HeaderText = "Unit Price",
            FillWeight = 15,
            ReadOnly = false
        });

        grid.CellValueChanged += (_, _) => UpdateTotal();

        grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (grid.IsCurrentCellDirty)
            {
                grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        };

        grid.EditingControlShowing += (_, e) =>
        {
            DataGridViewColumn? column = grid.CurrentCell?.OwningColumn;

            if (column?.Name == "UnitPrice" &&
                e.Control is TextBox textBox)
            {
                textBox.KeyPress += (_, keyEvent) =>
                {
                    if (!char.IsControl(keyEvent.KeyChar) &&
                        !char.IsDigit(keyEvent.KeyChar) &&
                        keyEvent.KeyChar != '.' &&
                        keyEvent.KeyChar != ',')
                    {
                        keyEvent.Handled = true;
                    }
                };
            }
        };

        grid.DataError += (_, e) =>
        {
            e.Cancel = true;
        };
    }

    private void AddReadOnlyColumn(
        string property,
        string heading,
        float weight)
    {
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = property,
            DataPropertyName = property,
            HeaderText = heading,
            FillWeight = weight,
            ReadOnly = true
        });
    }

    private void LoadItems()
    {
        MedicationRepository catalogue = new();

        foreach (PrescriptionItem item in items)
        {
            Medication? medication = catalogue.GetByName(
                item.MedicationName
            );

            string price = medication != null &&
                medication.UnitPrice > 0
                ? medication.UnitPrice.ToString("0.00")
                : "0.00";

            int rowIndex = grid.Rows.Add(
                item.MedicationName,
                item.Dosage,
                item.Frequency,
                item.Quantity,
                price
            );

            grid.Rows[rowIndex].Tag = item.PrescriptionItemId;

            if (medication != null)
            {
                if (medication.StockQuantity < item.Quantity)
                {
                    grid.Rows[rowIndex].DefaultCellStyle.BackColor =
                        Color.FromArgb(254, 226, 226);

                    grid.Rows[rowIndex].Cells["Medication"].ToolTipText =
                        $"Only {medication.StockQuantity} " +
                        $"{medication.Unit}(s) in stock.";
                }
                else if (medication.IsLowStock)
                {
                    grid.Rows[rowIndex].DefaultCellStyle.BackColor =
                        Color.FromArgb(254, 249, 195);
                }
            }
        }

        UpdateTotal();
    }

    private bool TryGetUnitPrices(
        out Dictionary<int, decimal> prices,
        out string error)
    {
        prices = new();
        error = string.Empty;

        foreach (DataGridViewRow row in grid.Rows)
        {
            object? priceValue = row.Cells["UnitPrice"].Value;

            string priceText = Convert.ToString(
                priceValue,
                CultureInfo.CurrentCulture
            ) ?? "";

            if (!decimal.TryParse(
                priceText,
                NumberStyles.Number,
                CultureInfo.CurrentCulture,
                out decimal price))
            {
                if (!decimal.TryParse(
                    priceText,
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out price))
                {
                    error = "Please enter a valid unit price for every medication.";
                    return false;
                }
            }

            if (price <= 0)
            {
                error =
                    "Every medication must have a unit price greater than zero.";
                return false;
            }

            int itemId = Convert.ToInt32(row.Tag);

            prices.Add(itemId, price);
        }

        return prices.Count > 0;
    }

    private void UpdateTotal()
    {
        decimal total = 0;

        foreach (DataGridViewRow row in grid.Rows)
        {
            string text = Convert.ToString(
                row.Cells["UnitPrice"].Value,
                CultureInfo.CurrentCulture
            ) ?? "0";

            if (decimal.TryParse(
                text,
                NumberStyles.Number,
                CultureInfo.CurrentCulture,
                out decimal price))
            {
                int quantity = Convert.ToInt32(
                    row.Cells["Quantity"].Value
                );

                total += price * quantity;
            }
        }

        lblTotal.Text = $"Total medication cost: {total:N2}";
    }

    private void ConfirmDispensing()
    {
        if (!grid.EndEdit())
        {
            return;
        }

        if (!TryGetUnitPrices(out Dictionary<int, decimal> prices,
            out string error))
        {
            MessageBox.Show(
                error,
                "Dispensing Validation",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );

            return;
        }

        decimal total = 0;

        foreach (PrescriptionItem item in items)
        {
            total += item.Quantity *
                prices[item.PrescriptionItemId];
        }

        DialogResult confirmation = MessageBox.Show(
            $"Dispense all {items.Count} medication item(s) for " +
            $"{prescription.PatientName}?\n\n" +
            $"Total charge: {total:N2}\n\n" +
            "An unpaid bill will be created for this amount.",
            "Confirm Dispensing",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question
        );

        if (confirmation != DialogResult.Yes)
        {
            return;
        }

        UnitPrices = prices;
        TotalAmount = total;

        DialogResult = DialogResult.OK;
        Close();
    }

    private static Button CreateButton(
        string text,
        Color background,
        int width,
        Color? foreground = null)
    {
        return new Button
        {
            Text = text,
            Size = new Size(width, 38),
            BackColor = background,
            ForeColor = foreground ?? Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(5)
        };
    }
}