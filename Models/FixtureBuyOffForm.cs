namespace BuyOff.Models
{
    public class FixtureBuyOffForm
    {
        public int Id { get; set; }
        public string? Originator { get; set; }
        public DateTime Date { get; set; } = DateTime.Now;
        public string? FixtureDescription { get; set; }
        public string? SerialNumber { get; set; }
        public string? Vendor { get; set; }
        public string? Status { get; set; }
        public DateTime? CreatedAt { get; set; }
        public string? Description { get; set; }

        public bool CompliantWorkmanship { get; set; }
        public string? RemarksWorkmanship { get; set; }
        public string? PhotoWorkmanship { get; set; }

        public bool CompliantSpecialCriteria { get; set; }
        public string? RemarksSpecialCriteria { get; set; }
        public string? ESDStatus { get; set; }
        public string? RoHSStatus { get; set; }
        public string? PhotoSpecialCriteria { get; set; }

        public int SampleSize { get; set; }
        public string? TestResultsData { get; set; }
        public string? PhotoTestResult { get; set; }

        public string? OutstandingIssuesData { get; set; }
        public string? PhotoOutstandingIssues { get; set; }

        public bool IsConditionalBuyOff { get; set; }
        public string? PhotoConditional { get; set; }

        public bool Doc_ControlPlan { get; set; }
        public bool Doc_PFMEA { get; set; }
        public bool Doc_MAI { get; set; }
        public bool Doc_WI { get; set; }
        public bool Doc_Others { get; set; }
        public string? PhotoDocument { get; set; }

        public string? GeneralRemarks { get; set; }
        public string? ManagerApprover { get; set; }
        public string? QAApprover { get; set; }
        public string? EHSApprover { get; set; }
        public DateTime? QAAppDate { get; set; }
        public DateTime? ManagerAppDate { get; set; }
        public DateTime? EHSAppDate { get; set; }
        public string? Workmanship_Photo1 { get; set; }
        public string? Workmanship_Photo2 { get; set; }
        public string? Workmanship_Photo3 { get; set; }
        public string? Workmanship_Photo4 { get; set; }
        public string? Workmanship_Photo5 { get; set; }
        public string? Workmanship_Photo6 { get; set; }
        public string? Workmanship_Photo7 { get; set; }
        public string? Workmanship_Photo8 { get; set; }
        public string? Workmanship_Photo9 { get; set; }
        public string? Workmanship_Photo10 { get; set; }

        public string? SpecialCriteria_Photo1 { get; set; }
        public string? SpecialCriteria_Photo2 { get; set; }
        public string? SpecialCriteria_Photo3 { get; set; }
        public string? SpecialCriteria_Photo4 { get; set; }
        public string? SpecialCriteria_Photo5 { get; set; }
        public string? SpecialCriteria_Photo6 { get; set; }
        public string? SpecialCriteria_Photo7 { get; set; }
        public string? SpecialCriteria_Photo8 { get; set; }
        public string? SpecialCriteria_Photo9 { get; set; }
        public string? SpecialCriteria_Photo10 { get; set; }

        public string? TestResult_Photo1 { get; set; }
        public string? TestResult_Photo2 { get; set; }
        public string? TestResult_Photo3 { get; set; }
        public string? TestResult_Photo4 { get; set; }
        public string? TestResult_Photo5 { get; set; }
        public string? TestResult_Photo6 { get; set; }
        public string? TestResult_Photo7 { get; set; }
        public string? TestResult_Photo8 { get; set; }
        public string? TestResult_Photo9 { get; set; }
        public string? TestResult_Photo10 { get; set; }

        public string? OutstandingIssues_Photo1 { get; set; }
        public string? OutstandingIssues_Photo2 { get; set; }
        public string? OutstandingIssues_Photo3 { get; set; }
        public string? OutstandingIssues_Photo4 { get; set; }
        public string? OutstandingIssues_Photo5 { get; set; }
        public string? OutstandingIssues_Photo6 { get; set; }
        public string? OutstandingIssues_Photo7 { get; set; }
        public string? OutstandingIssues_Photo8 { get; set; }
        public string? OutstandingIssues_Photo9 { get; set; }
        public string? OutstandingIssues_Photo10 { get; set; }

        public string? Conditional_Photo1 { get; set; }
        public string? Conditional_Photo2 { get; set; }
        public string? Conditional_Photo3 { get; set; }
        public string? Conditional_Photo4 { get; set; }
        public string? Conditional_Photo5 { get; set; }
        public string? Conditional_Photo6 { get; set; }
        public string? Conditional_Photo7 { get; set; }
        public string? Conditional_Photo8 { get; set; }
        public string? Conditional_Photo9 { get; set; }
        public string? Conditional_Photo10 { get; set; }

        public string? Document_Photo1 { get; set; }
        public string? Document_Photo2 { get; set; }
        public string? Document_Photo3 { get; set; }
        public string? Document_Photo4 { get; set; }
        public string? Document_Photo5 { get; set; }
        public string? Document_Photo6 { get; set; }
        public string? Document_Photo7 { get; set; }
        public string? Document_Photo8 { get; set; }
        public string? Document_Photo9 { get; set; }
        public string? Document_Photo10 { get; set; }
    }
}
