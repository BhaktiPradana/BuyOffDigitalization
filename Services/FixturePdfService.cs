using iTextSharp.text;
using iTextSharp.text.pdf;
using iTextSharp.text.pdf.draw;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text.Json;

namespace BuyOff.Services
{
    public class FixturePdfService
    {
        private readonly IConfiguration _config;

        private static readonly string LOGO_PATH = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "OSI_logo.png");
        private static readonly string FONT_FOLDER = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "fonts");
        private static readonly string HANDWRITING_FONT_PATH = Path.Combine(FONT_FOLDER, "BRS.ttf");

        private static readonly Font FONT_TITLE = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 16);
        private static readonly Font FONT_SUBTITLE = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 11);
        private static readonly Font FONT_BOLD = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 9);
        private static readonly Font FONT_NORMAL = FontFactory.GetFont(FontFactory.HELVETICA, 9);
        private static readonly Font FONT_SMALL = FontFactory.GetFont(FontFactory.HELVETICA, 8);
        private static readonly Font FONT_HEADER_WHITE = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 9, BaseColor.WHITE);
        private static readonly Font FONT_VERIFICATION = FontFactory.GetFont(FontFactory.HELVETICA, 6, BaseColor.DARK_GRAY);

        private static readonly BaseColor BG_SECTION = new BaseColor(240, 240, 240);
        private static readonly BaseColor BG_DARK = new BaseColor(60, 60, 60);

        private static readonly BaseFont BASE_HANDWRITING;
        private static readonly Font FONT_HANDWRITING;

        static FixturePdfService()
        {
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
            try
            {
                if (File.Exists(HANDWRITING_FONT_PATH))
                    BASE_HANDWRITING = BaseFont.CreateFont(HANDWRITING_FONT_PATH, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
                else
                    BASE_HANDWRITING = BaseFont.CreateFont(BaseFont.HELVETICA_OBLIQUE, BaseFont.CP1252, BaseFont.NOT_EMBEDDED);
            }
            catch
            {
                BASE_HANDWRITING = BaseFont.CreateFont(BaseFont.HELVETICA_OBLIQUE, BaseFont.CP1252, BaseFont.NOT_EMBEDDED);
            }
            FONT_HANDWRITING = new Font(BASE_HANDWRITING, 11, Font.NORMAL, new BaseColor(0, 85, 165));
        }

        public FixturePdfService(IConfiguration config)
        {
            _config = config;
        }

        public byte[] GenerateFixtureBuyOffPdf(dynamic form)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                Document doc = new Document(PageSize.A4, 25f, 25f, 25f, 40f);
                PdfWriter writer = PdfWriter.GetInstance(doc, ms);

                writer.PageEvent = new FixturePdfFooterEvent();

                doc.Open();
                RenderHeader(doc);
                PdfPTable infoTable = new PdfPTable(4) { WidthPercentage = 100, SpacingBefore = 10f };
                infoTable.SetWidths(new float[] { 2f, 3f, 2f, 3f });

                AddInfoRow(infoTable, "Originator", (string)form.Originator, "Date", form.Date?.ToString("dd-MMM-yyyy"));
                AddInfoRow(infoTable, "Description", (string)form.FixtureDescription, "Serial Number", (string)form.SerialNumber);
                AddInfoRow(infoTable, "Vendor", (string)form.Vendor, "Status", (string)form.Status);
                doc.Add(infoTable);
                Paragraph sectionTitle = new Paragraph("\nBUY OFF DETAILS", FONT_SUBTITLE);
                sectionTitle.SpacingAfter = 5f;
                doc.Add(sectionTitle);

                PdfPTable mainTable = new PdfPTable(10) { WidthPercentage = 100 };
                AddSectionHeader(mainTable, "1. Compliant to Workmanship Standard?");
                AddChecklistRow(mainTable, "Is Compliant?", (bool?)form.CompliantWorkmanship);
                AddRemarkRow(mainTable, "Remarks", (string)form.RemarksWorkmanship);
                AddSectionHeader(mainTable, "2. Compliant with special criteria (if any)");
                AddChecklistRow(mainTable, "Criteria Compliant?", (bool?)form.CompliantSpecialCriteria);
                AddTriStateChecklistRow(mainTable, "ESD Safe", (string)form.ESDStatus);
                AddTriStateChecklistRow(mainTable, "RoHS Compliant", (string)form.RoHSStatus);
                AddRemarkRow(mainTable, "Remarks", (string)form.RemarksSpecialCriteria);

                doc.Add(mainTable);
                RenderDynamicTable(doc, "3. Test Result (Min 10 PCBA’s) - Sample Size: " + form.SampleSize,
                    (string)form.TestResultsData, new[] { "Defects", "Cause", "Action", "Remarks" });

                RenderDynamicTable(doc, "4. Outstanding Issues",
                    (string)form.OutstandingIssuesData, new[] { "Issues", "Responsibility", "Status", "Remarks" });
                PdfPTable bottomTable = new PdfPTable(10) { WidthPercentage = 100, SpacingBefore = 10f };
                AddSectionHeader(bottomTable, "5. Is this a conditional buy-off?");
                AddChecklistRow(bottomTable, "Conditional Buy-off", (bool?)form.IsConditionalBuyOff);

                AddSectionHeader(bottomTable, "6. Document Update");
                string docs = "";
                if (form.Doc_ControlPlan == true) docs += "Control Plan, ";
                if (form.Doc_PFMEA == true) docs += "PFMEA, ";
                if (form.Doc_MAI == true) docs += "MAI, ";
                if (form.Doc_WI == true) docs += "WI, ";
                if (form.Doc_Others == true) docs += "Others";
                AddRemarkRow(bottomTable, "Updated Docs", docs.TrimEnd(',', ' '));

                AddSectionHeader(bottomTable, "7. General Remarks");
                AddRemarkRow(bottomTable, "Notes", (string)form.GeneralRemarks);
                doc.Add(bottomTable);
                RenderApprovalSection(doc, form);
                doc.NewPage();
                RenderHeader(doc);
                RenderAttachmentPage(doc, form);

                doc.Close();
                return ms.ToArray();
            }
        }

        #region Helpers

        private void RenderHeader(Document doc)
        {
            PdfPTable header = new PdfPTable(12) { WidthPercentage = 100 };
            header.SetWidths(new float[] { 0.5f, 2.2f, 2.2f, 2.2f, 1f, 1.3f, 1.3f, 1.5f, 1.5f, 2f, 2f, 0.5f });

            PdfPCell logoCell = new PdfPCell() { Colspan = 5, Border = Rectangle.BOTTOM_BORDER, BorderWidthBottom = 1.5f, Padding = 10, VerticalAlignment = Element.ALIGN_MIDDLE };
            if (File.Exists(LOGO_PATH))
            {
                Image logo = Image.GetInstance(LOGO_PATH);
                logo.ScaleToFit(120f, 50f);
                logoCell.AddElement(logo);
            }
            header.AddCell(logoCell);

            PdfPCell titleCell = new PdfPCell(new Phrase("PROCESS FIXTURE AND TOOLING\nBUY OFF CHECKLIST", FONT_TITLE))
            {
                Colspan = 7,
                HorizontalAlignment = Element.ALIGN_CENTER,
                VerticalAlignment = Element.ALIGN_MIDDLE,
                Border = Rectangle.BOTTOM_BORDER,
                BorderWidthBottom = 1.5f,
                BackgroundColor = new BaseColor(245, 245, 245)
            };
            header.AddCell(titleCell);
            doc.Add(header);
        }

        private void RenderApprovalSection(Document doc, dynamic form)
        {
            doc.Add(new Paragraph("\n8. APPROVAL", FONT_BOLD));
            PdfPTable table = new PdfPTable(3) { WidthPercentage = 100, SpacingBefore = 5f };
            string status = (string)form.Status ?? "DRAFT";

            table.AddCell(CreateSignatureCell("Manager Approved:", (string)form.ManagerApprover, (DateTime?)form.ManagerAppDate, status, "Manager"));
            table.AddCell(CreateSignatureCell("QA Approved:", (string)form.QAApprover, (DateTime?)form.QAAppDate, status, "QA"));
            table.AddCell(CreateSignatureCell("EHS Approved:", (string)form.EHSApprover, (DateTime?)form.EHSAppDate, status, "EHS"));

            doc.Add(table);
        }

        private PdfPCell CreateSignatureCell(string title, string name, DateTime? date, string status, string role)
        {
            PdfPCell cell = new PdfPCell() { Border = Rectangle.BOX, Padding = 5f, MinimumHeight = 75f };
            cell.AddElement(new Paragraph(title, FONT_BOLD) { Leading = 10f });

            bool isSigned = !string.IsNullOrEmpty(name) && status != "DRAFT" && status != "REJECTED";

            if (isSigned)
            {
                PdfPTable inner = new PdfPTable(new float[] { 1f, 9f }) { WidthPercentage = 100 };
                inner.AddCell(new PdfPCell(new Phrase("X", new Font(BASE_HANDWRITING, 10, Font.NORMAL, new BaseColor(0, 85, 165)))) { Border = 0 });

                PdfPCell nameCell = new PdfPCell() { Border = 0 };
                nameCell.AddElement(new Paragraph(name, FONT_HANDWRITING) { Leading = 11f });
                nameCell.AddElement(new Chunk(new LineSeparator(0.5f, 100, new BaseColor(0, 85, 165), Element.ALIGN_LEFT, -1f)));
                nameCell.AddElement(new Paragraph($"Date: {date?.ToString("dd-MMM-yyyy")}", FONT_NORMAL) { Leading = 10f });

                nameCell.AddElement(new Paragraph($"Digitally Signed: {date?.ToString("dd-MMM-yy HH:mm")}", FONT_VERIFICATION) { Leading = 7f });

                inner.AddCell(nameCell);
                cell.AddElement(inner);
            }
            else
            {
                cell.AddElement(new Paragraph("\n\n________________\n(Pending)", FONT_SMALL) { Alignment = Element.ALIGN_CENTER });
            }
            return cell;
        }

        private void RenderDynamicTable(Document doc, string title, string jsonData, string[] headers)
        {
            doc.Add(new Paragraph("\n" + title, FONT_BOLD));
            PdfPTable table = new PdfPTable(headers.Length) { WidthPercentage = 100, SpacingBefore = 5f };

            foreach (var h in headers)
                table.AddCell(new PdfPCell(new Phrase(h, FONT_HEADER_WHITE)) { BackgroundColor = BG_DARK, HorizontalAlignment = Element.ALIGN_CENTER, Padding = 4 });

            if (!string.IsNullOrEmpty(jsonData))
            {
                try
                {
                    var rows = JsonSerializer.Deserialize<List<Dictionary<string, string>>>(jsonData);
                    foreach (var row in rows)
                        foreach (var h in headers)
                            table.AddCell(new PdfPCell(new Phrase(row.ContainsKey(h) ? row[h] : "-", FONT_NORMAL)) { Padding = 4 });
                }
                catch { }
            }

            if (table.Rows.Count == 1)
                table.AddCell(new PdfPCell(new Phrase("No data available", FONT_NORMAL)) { Colspan = headers.Length, HorizontalAlignment = Element.ALIGN_CENTER, Padding = 5 });

            doc.Add(table);
        }

        private void AddInfoRow(PdfPTable table, string lbl1, string val1, string lbl2, string val2)
        {
            table.AddCell(new PdfPCell(new Phrase(lbl1, FONT_BOLD)) { Border = 0, PaddingBottom = 5 });
            table.AddCell(new PdfPCell(new Phrase(": " + (val1 ?? "-"), FONT_NORMAL)) { Border = 0 });
            table.AddCell(new PdfPCell(new Phrase(lbl2, FONT_BOLD)) { Border = 0 });
            table.AddCell(new PdfPCell(new Phrase(": " + (val2 ?? "-"), FONT_NORMAL)) { Border = 0 });
        }

        private void AddSectionHeader(PdfPTable table, string title)
        {
            table.AddCell(new PdfPCell(new Phrase(title, FONT_BOLD)) { Colspan = 10, BackgroundColor = BG_SECTION, Padding = 5 });
        }

        private void AddChecklistRow(PdfPTable table, string label, bool? value)
        {
            table.AddCell(new PdfPCell(new Phrase(label, FONT_NORMAL)) { Colspan = 7, Padding = 4 });
            string status = value == true ? "[ X ] YES   [   ] NO" : (value == false ? "[   ] YES   [ X ] NO" : "[   ] YES   [   ] NO");
            table.AddCell(new PdfPCell(new Phrase(status, FONT_BOLD)) { Colspan = 3, HorizontalAlignment = Element.ALIGN_CENTER });
        }

        private void AddTriStateChecklistRow(PdfPTable table, string label, string value)
        {
            table.AddCell(new PdfPCell(new Phrase(label, FONT_NORMAL)) { Colspan = 6, Padding = 4 });
            string v = value?.ToUpper();
            string status = $"{(v == "YES" ? "[X]" : "[ ]")} YES  {(v == "NO" ? "[X]" : "[ ]")} NO  {(v == "N/A" ? "[X]" : "[ ]")} N/A";
            table.AddCell(new PdfPCell(new Phrase(status, FONT_SMALL)) { Colspan = 4, HorizontalAlignment = Element.ALIGN_CENTER });
        }

        private void AddRemarkRow(PdfPTable table, string label, string remark)
        {
            table.AddCell(new PdfPCell(new Phrase(label, FONT_BOLD)) { Colspan = 2, Padding = 4 });
            table.AddCell(new PdfPCell(new Phrase(remark ?? "-", FONT_NORMAL)) { Colspan = 8, Padding = 4 });
        }

        private void RenderAttachmentPage(Document doc, dynamic form)
        {
            doc.Add(new Paragraph("\nATTACHMENT: INSPECTION PHOTOS", FONT_SUBTITLE) { Alignment = Element.ALIGN_CENTER });
            PdfPTable grid = new PdfPTable(2) { WidthPercentage = 100, SpacingBefore = 10f };
            grid.SetWidths(new float[] { 1f, 1f });

            var fields = new List<(string Label, string Prefix)> {
        ("Workmanship", "Workmanship"),
        ("Special Criteria", "SpecialCriteria"),
        ("Test Result", "TestResult"),
        ("Outstanding Issues", "OutstandingIssues"),
        ("Conditional", "Conditional"),
        ("Document", "Document")
    };

            try
            {
                foreach (var field in fields)
                {
                    var photoPaths = new List<string>();

                    for (int i = 1; i <= 10; i++)
                    {

                        string propName = $"{field.Prefix}_Photo{i}";
                        try
                        {
                            var path = (string)GetPropertyValue(form, propName);
                            if (!string.IsNullOrWhiteSpace(path)) photoPaths.Add(path);
                        }
                        catch {  }
                    }

                    if (photoPaths.Count == 0)
                    {
                        string legacyPropName = "Photo" + field.Prefix;
                        try
                        {
                            string legacyVal = (string)GetPropertyValue(form, legacyPropName);
                            if (!string.IsNullOrEmpty(legacyVal))
                            {
                                var splitPaths = legacyVal.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                                foreach (var p in splitPaths) photoPaths.Add(p.Trim());
                            }
                        }
                        catch { }
                    }

                    int photoIndex = 1;
                    foreach (var path in photoPaths)
                    {
                        AddPhotoToGrid(grid, path, $"{field.Label} Photo #{photoIndex}");
                        photoIndex++;
                    }
                }
            }
            catch (Exception ex)
            {
                PdfPCell errorCell = new PdfPCell(new Phrase("Error processing photos: " + ex.Message, FONT_SMALL)) { Colspan = 2, Border = 0 };
                grid.AddCell(errorCell);
            }

            if (grid.Rows.Count > 0)
            {
                doc.Add(grid);
            }
            else
            {
                Paragraph noPhoto = new Paragraph("No photos attached to this report.", FONT_NORMAL);
                noPhoto.Alignment = Element.ALIGN_CENTER;
                doc.Add(noPhoto);
            }
        }
        private object GetPropertyValue(object obj, string propertyName)
        {
            var property = obj.GetType().GetProperty(propertyName);
            return property?.GetValue(obj, null);
        }
        private void AddPhotoToGrid(PdfPTable grid, string path, string label)
        {
            if (string.IsNullOrWhiteSpace(path)) return;

            PdfPCell cell = new PdfPCell() { Padding = 8, Border = Rectangle.BOX, HorizontalAlignment = Element.ALIGN_CENTER, VerticalAlignment = Element.ALIGN_MIDDLE };
            var settings = _config.GetSection("FtpSettings");

            try
            {
                string ftpUrl = $"{settings["Server"]}{settings["BasePath"]}{path.Trim()}";
                using (WebClient client = new WebClient())
                {
                    client.Credentials = new NetworkCredential(settings["Username"], settings["Password"]);
                    byte[] bytes = client.DownloadData(ftpUrl);
                    Image img = Image.GetInstance(bytes);
                    img.ScaleToFit(240f, 180f);
                    img.Alignment = Element.ALIGN_CENTER;
                    cell.AddElement(img);
                }
            }
            catch
            {
                Paragraph errPara = new Paragraph($"[Image Not Found]\n{path}", FONT_SMALL);
                errPara.Alignment = Element.ALIGN_CENTER;
                cell.AddElement(errPara);
            }
            Paragraph caption = new Paragraph(label, FONT_BOLD);
            caption.Alignment = Element.ALIGN_CENTER;
            caption.SpacingBefore = 3f;
            cell.AddElement(caption);

            grid.AddCell(cell);
        }
        #endregion
    }

    public class FixturePdfFooterEvent : PdfPageEventHelper
    {
        public override void OnEndPage(PdfWriter writer, Document document)
        {
            PdfContentByte cb = writer.DirectContent;
            BaseFont bf = BaseFont.CreateFont(BaseFont.HELVETICA, BaseFont.CP1252, BaseFont.NOT_EMBEDDED);
            cb.BeginText();
            cb.SetFontAndSize(bf, 7);
            float x = 25f; float y = 20f;
            float w = document.PageSize.Width - 25f;
            cb.ShowTextAligned(PdfContentByte.ALIGN_LEFT, "F-AD-ENG-13 Rev. C", x, y + 10, 0);
            cb.ShowTextAligned(PdfContentByte.ALIGN_LEFT, "Form Originator: Pahala Sianturi", x, y, 0);
            cb.ShowTextAligned(PdfContentByte.ALIGN_RIGHT, "Form Effective Date: 22 Jan 21", w, y, 0);
            cb.EndText();
        }
    }
}
