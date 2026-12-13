namespace VetKlinikRHTS.Models
{
    public class ReportViewModel
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }

        public int TotalAppointments { get; set; }
        public int CompletedAppointments { get; set; }
        public int CancelledAppointments { get; set; }
        public decimal TotalRevenue { get; set; }

        public List<VetSummaryRow> VetSummaries { get; set; } = new();
        public List<VaccineRecord> DueVaccinations { get; set; } = new();
    }

    public class VetSummaryRow
    {
        public int VeterinarianId { get; set; }
        public string VeterinarianName { get; set; } = string.Empty;
        public string ClinicName { get; set; } = string.Empty;
        public int TotalCount { get; set; }
        public int CompletedCount { get; set; }
        public int CancelledCount { get; set; }
        public decimal Revenue { get; set; }
    }
}