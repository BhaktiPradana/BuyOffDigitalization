using iTextSharp.text;
using iTextSharp.text.pdf;
using iTextSharp.text.pdf.draw;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;

namespace BuyOff.Services
{
    public class PdfService
    {
        private readonly IConfiguration _config;
        private static readonly string LOGO_PATH = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "OSI_logo.png");
        private static readonly string FONT_FOLDER = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "fonts");
        private static readonly string HANDWRITING_FONT_PATH = Path.Combine(FONT_FOLDER, "BRS.ttf");

        private static readonly Font FONT_BOLD = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 9);
        private static readonly Font FONT_TITLE = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 16);
        private static readonly Font FONT_NORMAL = FontFactory.GetFont(FontFactory.HELVETICA, 9);
        private static readonly Font FONT_HEADER_WHITE = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 9, BaseColor.WHITE);
        private static readonly Font FONT_VERIFICATION = FontFactory.GetFont(FontFactory.HELVETICA, 6, BaseColor.DARK_GRAY);
        private static readonly Font FONT_SIGNING_AS = FontFactory.GetFont(FontFactory.HELVETICA, 5, BaseColor.GRAY);
        private static readonly Font FONT_NOTE = FontFactory.GetFont(FontFactory.HELVETICA_OBLIQUE, 8, BaseColor.BLACK);

        private static readonly BaseFont BASE_HANDWRITING;
        private static readonly Font FONT_HANDWRITING;

        static PdfService()
        {
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

            try
            {
                if (File.Exists(HANDWRITING_FONT_PATH))
                    BASE_HANDWRITING = BaseFont.CreateFont(HANDWRITING_FONT_PATH, BaseFont.IDENTITY_H, BaseFont.EMBEDDED);
                else
                    BASE_HANDWRITING = FontFactory.GetFont(FontFactory.HELVETICA_OBLIQUE, BaseFont.WINANSI, BaseFont.EMBEDDED).BaseFont;
            }
            catch (Exception ex)
            {

                BASE_HANDWRITING = BaseFont.CreateFont(BaseFont.HELVETICA_OBLIQUE, BaseFont.CP1252, BaseFont.NOT_EMBEDDED);
            }

            FONT_HANDWRITING = new Font(BASE_HANDWRITING, 11, Font.NORMAL, new BaseColor(0, 85, 165));
        }
        public PdfService(IConfiguration config)
        {
            _config = config;
        }
        public byte[] GenerateBuyOffPdf(dynamic form)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                Document doc = new Document(PageSize.A4, 20f, 20f, 20f, 30f);
                PdfWriter writer = PdfWriter.GetInstance(doc, ms);
                writer.PageEvent = new PdfFooterEvent();
                doc.Open();
                RenderHeader(doc);
                PdfPTable table = new PdfPTable(12);
                table.WidthPercentage = 100;
                table.SetWidths(new float[] { 0.5f, 2.2f, 2.2f, 2.2f, 1f, 1.3f, 1.3f, 1.5f, 1.5f, 2f, 2f, 0.5f });
                AddEmptyRow(table, 12, 15f);
                string[] labels = { "Customer", "Model", "Revision", "Vendor Name", "Vendor Ref No", "Fabrication Date", "New / Replacement ?" };
                string[] values = { (string)form.Customer, (string)form.ModelName, (string)form.Revision, (string)form.VendorName, (string)form.VendorRefNo, form.FabricationDate?.ToString("dd-MMM-yyyy"), (string)form.ToolingType };

                for (int i = 0; i < labels.Length; i++)
                {
                    table.AddCell(new PdfPCell() { Border = 0 });
                    table.AddCell(new PdfPCell(new Phrase(labels[i], FONT_BOLD))
                    {
                        Border = 0,
                        Colspan = 2,
                        PaddingBottom = 5f,
                        VerticalAlignment = Element.ALIGN_MIDDLE
                    });
                    table.AddCell(new PdfPCell(new Phrase(": " + (values[i] ?? "-"), FONT_NORMAL))
                    {
                        Colspan = 8,
                        Border = 0,
                        PaddingBottom = 5f,
                        VerticalAlignment = Element.ALIGN_MIDDLE
                    });

                    table.AddCell(new PdfPCell() { Border = 0 });
                }

                AddEmptyRow(table, 12, 10f);

                var hBG = new BaseColor(60, 60, 60);
                table.AddCell(new PdfPCell() { Border = 0 });
                table.AddCell(CreateMergedCell("Item Description", 3, FONT_HEADER_WHITE, true, hBG));
                table.AddCell(CreateMergedCell("Result", 3, FONT_HEADER_WHITE, true, hBG));
                table.AddCell(CreateMergedCell("PASS/FAIL", 2, FONT_HEADER_WHITE, true, hBG));
                table.AddCell(CreateMergedCell("REMARKS", 2, FONT_HEADER_WHITE, true, hBG));
                table.AddCell(new PdfPCell() { Border = 0 });

                table.AddCell(new PdfPCell() { Border = 0 });
                PdfPCell artworkDesc = CreateMergedCell("", 3, FONT_NORMAL);
                artworkDesc.AddElement(new Phrase("Artwork (checkplot) from Supplier :", FONT_NORMAL));
                artworkDesc.AddElement(new Phrase("  - fiducial", FONT_NORMAL));
                artworkDesc.AddElement(new Phrase("  - opening/aperture", FONT_NORMAL));
                table.AddCell(artworkDesc);
                table.AddCell(CreateMergedCell("Matching with stencil and PCB", 3, FONT_NORMAL));
                table.AddCell(CreatePassFailCell((bool)form.Pass_Artwork));
                table.AddCell(CreateMergedCell((string)form.Result_Artwork ?? "-", 2, FONT_NORMAL));
                table.AddCell(new PdfPCell() { Border = 0 });

                AddMainDataRow(table, "Stencil opening/aperture againts PCB", "Matching with stencil", (bool)form.Pass_OpeningStencil, (string)form.Result_OpeningStencil);

                string[] inspLabels = { "Stencil opening is correct", "Stencil frame is not warped", "Mounting orientation", "No Damage", "No Scratch", "No Dented" };
                bool[] inspPass = { form.Pass_InspCorrect, form.Pass_FrameNotWarped, form.Pass_MountingOrient, form.Pass_NoDamage, form.Pass_NoScratch, form.Pass_NoDented };
                for (int i = 0; i < 6; i++)
                {
                    table.AddCell(new PdfPCell() { Border = 0 });
                    if (i == 0)
                    {
                        PdfPCell mCell = CreateMergedCell("Stencil Inspection", 3, FONT_NORMAL, true);
                        mCell.Rowspan = 6; mCell.VerticalAlignment = Element.ALIGN_MIDDLE;
                        table.AddCell(mCell);
                    }
                    table.AddCell(CreateMergedCell(inspLabels[i], 3, FONT_NORMAL));
                    table.AddCell(CreatePassFailCell(inspPass[i]));
                    table.AddCell(CreateMergedCell("-", 2, FONT_NORMAL, true));
                    table.AddCell(new PdfPCell() { Border = 0 });
                }

                string[] tensions = { (string)form.Tension_1, (string)form.Tension_2, (string)form.Tension_3, (string)form.Tension_4, (string)form.Tension_5 };
                bool[] tensionPass = { form.Pass_Tension_1, form.Pass_Tension_2, form.Pass_Tension_3, form.Pass_Tension_4, form.Pass_Tension_5 };
                for (int i = 0; i < 5; i++)
                {
                    table.AddCell(new PdfPCell() { Border = 0 });
                    if (i == 0)
                    {
                        PdfPCell mCell = CreateMergedCell("Stencil Tension **", 3, FONT_NORMAL, true);
                        mCell.Rowspan = 5; mCell.VerticalAlignment = Element.ALIGN_MIDDLE;
                        table.AddCell(mCell);
                    }
                    table.AddCell(new PdfPCell(new Phrase((i + 1).ToString(), FONT_NORMAL)) { HorizontalAlignment = Element.ALIGN_CENTER });
                    table.AddCell(CreateMergedCell(tensions[i] ?? "0", 2, FONT_NORMAL, true));
                    table.AddCell(CreatePassFailCell(tensionPass[i]));
                    if (i == 0)
                    {
                        PdfPCell rCell = CreateMergedCell("Stencil Tension PASS if the tension is 30 - 50 N/cm", 2, FONT_NOTE, true);
                        rCell.Rowspan = 5; rCell.VerticalAlignment = Element.ALIGN_MIDDLE;
                        table.AddCell(rCell);
                    }
                    table.AddCell(new PdfPCell() { Border = 0 });
                }

                AddMainDataRow(table, "Stencil Thickness", (string)form.StencilThickness ?? "-", true, "-");
                table.AddCell(new PdfPCell() { Border = 0 });
                PdfPCell noteWrapper = new PdfPCell() { Colspan = 10, Border = Rectangle.NO_BORDER, PaddingTop = 10f };
                PdfPTable noteTable = new PdfPTable(2);
                noteTable.WidthPercentage = 100;
                noteTable.SetWidths(new float[] { 0.4f, 9.6f });

                AddNoteRow(noteTable, "-", "Stencil detail inspection follow WI-AD-ENG-09 Clausa 8.1.2");
                AddNoteRow(noteTable, "**", "Stencil tension measurement numbering base on stencil measurement methods");

                noteWrapper.AddElement(new Phrase("Note :", FONT_BOLD));
                noteWrapper.AddElement(noteTable);
                table.AddCell(noteWrapper);
                table.AddCell(new PdfPCell() { Border = 0 });

                AddEmptyRow(table, 12, 10f);

                table.AddCell(new PdfPCell() { Border = 0 });
                table.AddCell(CreateMergedCell("Stencil Qualify to use? : " + (string)form.StencilQualify, 10, FONT_BOLD, false, new BaseColor(235, 235, 235)));
                table.AddCell(new PdfPCell() { Border = 0 });
                AddEmptyRow(table, 12, 5f);
                string currentStatus = (string)form.Status ?? "DRAFT";
                table.AddCell(new PdfPCell() { Border = 0 });
                table.AddCell(CreateSignatureCell("Inspect By:", (string)form.InspectBy, (DateTime?)form.InspectDate, 3, currentStatus, "Inspector"));
                table.AddCell(CreateSignatureCell("Verified By:", (string)form.VerifiedBy, (DateTime?)form.VerifiedDate, 4, currentStatus, "Engineer"));
                table.AddCell(CreateSignatureCell("Approved By:", (string)form.ApprovedBy, (DateTime?)form.ApprovedDate, 3, currentStatus, "Manager"));
                table.AddCell(new PdfPCell() { Border = 0 });

                doc.Add(table);
                doc.NewPage();
                RenderHeader(doc);
                doc.Add(new Paragraph("\nATTACHMENT: INSPECTION PHOTOS", FONT_TITLE) { Alignment = Element.ALIGN_CENTER });
                doc.Add(new Paragraph("Model: " + form.ModelName + "\n\n", FONT_NORMAL) { Alignment = Element.ALIGN_CENTER });

                PdfPTable photoGrid = new PdfPTable(2) { WidthPercentage = 100, SpacingBefore = 10f };
                photoGrid.SetWidths(new float[] { 1f, 1f });

                try
                {
                    string[] categories = { "Artwork", "OpeningStencil", "InspCorrect", "FrameNotWarped", "MountingOrient", "NoDamage", "NoScratch", "NoDented" };

                    foreach (var cat in categories)
                    {
                        for (int i = 1; i <= 10; i++)
                        {
                            string propName = $"{cat}_Photo{i}";
                            var propertyInfo = typeof(BuyOff.Models.BuyOffForm).GetProperty(propName);
                            if (propertyInfo == null) continue;

                            string path = (string)propertyInfo.GetValue(form, null);

                            if (!string.IsNullOrEmpty(path))
                            {
                                string cleanCatName = System.Text.RegularExpressions.Regex.Replace(cat, "([a-z])([A-Z])", "$1 $2");
                                string caption = $"{cleanCatName} - Photo {i}";

                                AddFtpPhoto(photoGrid, path.Trim(), caption);
                            }
                        }
                    }
                    if (photoGrid.Rows.Count > 0 && (photoGrid.Size % 2 != 0))
                    {
                        photoGrid.AddCell(new PdfPCell(new Phrase("")) { Border = 0 });
                    }

                    if (photoGrid.Rows.Count == 0)
                    {
                        PdfPCell emptyCell = new PdfPCell(new Phrase("No photos attached to this report.", FONT_NOTE))
                        { Colspan = 2, Border = 0, HorizontalAlignment = Element.ALIGN_CENTER, PaddingTop = 20f };
                        photoGrid.AddCell(emptyCell);
                    }
                }
                catch (Exception ex)
                {
                    PdfPCell errorCell = new PdfPCell(new Phrase("Error rendering photo grid: " + ex.Message, FONT_NOTE))
                    { Colspan = 2, Border = 0 };
                    photoGrid.AddCell(errorCell);
                }

                doc.Add(photoGrid);
                doc.Close();
                return ms.ToArray();
            }
        }
        #region Helpers
        private void AddNoteRow(PdfPTable table, string symbol, string text)
        {
            table.AddCell(new PdfPCell(new Phrase(symbol, FONT_NOTE)) { Border = 0, HorizontalAlignment = Element.ALIGN_RIGHT, PaddingRight = 5f });
            table.AddCell(new PdfPCell(new Phrase(text, FONT_NOTE)) { Border = 0, HorizontalAlignment = Element.ALIGN_LEFT });
        }
        private void AddFtpPhoto(PdfPTable table, string fileName, string caption)
        {
            var settings = _config.GetSection("FtpSettings");
            string ftpUrl = $"{settings["Server"]}{settings["BasePath"]}{fileName}";

            PdfPCell cell = new PdfPCell() { Border = Rectangle.BOX, Padding = 10f, HorizontalAlignment = Element.ALIGN_CENTER };
            try
            {
                using (WebClient client = new WebClient())
                {
                    client.Credentials = new NetworkCredential(settings["Username"], settings["Password"]);
                    byte[] imageBytes = client.DownloadData(ftpUrl);
                    Image img = Image.GetInstance(imageBytes);
                    img.ScaleToFit(240f, 180f);
                    cell.AddElement(img);
                }
            }
            catch { cell.AddElement(new Phrase($"[Image Error: {fileName}]", FONT_NOTE)); }

            Paragraph p = new Paragraph(caption, FONT_BOLD); p.Alignment = Element.ALIGN_CENTER;
            cell.AddElement(p);
            table.AddCell(cell);
        }

        private void AddMainDataRow(PdfPTable table, string item, string result, bool pass, string remark)
        {
            table.AddCell(new PdfPCell() { Border = 0 });
            table.AddCell(CreateMergedCell(item, 3, FONT_NORMAL));
            table.AddCell(CreateMergedCell(result, 3, FONT_NORMAL));
            table.AddCell(CreatePassFailCell(pass));
            table.AddCell(CreateMergedCell(remark ?? "-", 2, FONT_NORMAL));
            table.AddCell(new PdfPCell() { Border = 0 });
        }
        private void RenderHeader(Document doc)
        {
            PdfPTable header = new PdfPTable(12);
            header.WidthPercentage = 100;
            header.SetWidths(new float[] { 0.5f, 2.2f, 2.2f, 2.2f, 1f, 1.3f, 1.3f, 1.5f, 1.5f, 2f, 2f, 0.5f });

            PdfPCell logoCell = new PdfPCell() { Colspan = 5, Rowspan = 5, Border = Rectangle.BOTTOM_BORDER, BorderWidthBottom = 1.5f, Padding = 10, VerticalAlignment = Element.ALIGN_MIDDLE };
            if (File.Exists(LOGO_PATH))
            {
                Image logo = Image.GetInstance(LOGO_PATH);
                logo.ScaleToFit(140f, 60f);
                logo.Alignment = Element.ALIGN_CENTER;
                logoCell.AddElement(logo);
            }
            header.AddCell(logoCell);

            PdfPCell titleCell = new PdfPCell(new Phrase("STENCIL QUALIFICATION\nCHECKLIST", FONT_TITLE))
            {
                Colspan = 7,
                Rowspan = 5,
                HorizontalAlignment = Element.ALIGN_CENTER,
                VerticalAlignment = Element.ALIGN_MIDDLE,
                Border = Rectangle.BOTTOM_BORDER,
                BorderWidthBottom = 1.5f,
                BackgroundColor = new BaseColor(245, 245, 245)
            };
            header.AddCell(titleCell);
            doc.Add(header);
        }
        private PdfPCell CreateMergedCell(string text, int colspan, Font font, bool center = false, BaseColor bg = null)
        {
            PdfPCell cell = new PdfPCell(new Phrase(text, font)) { Colspan = colspan, Padding = 5, VerticalAlignment = Element.ALIGN_MIDDLE };
            if (center) cell.HorizontalAlignment = Element.ALIGN_CENTER;
            if (bg != null) cell.BackgroundColor = bg;
            return cell;
        }

        private PdfPCell CreatePassFailCell(bool isPass)
        {
            BaseColor color = isPass ? new BaseColor(0, 128, 0) : BaseColor.RED;
            PdfPCell cell = new PdfPCell(new Phrase(isPass ? "PASS" : "FAIL", FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 9, color)))
            { Colspan = 2, HorizontalAlignment = Element.ALIGN_CENTER, VerticalAlignment = Element.ALIGN_MIDDLE };
            return cell;
        }

        private PdfPCell CreateSignatureCell(string title, string name, DateTime? date, int colspan, string status, string targetRole)
        {
            PdfPCell cell = new PdfPCell() { Colspan = colspan, Border = Rectangle.NO_BORDER, PaddingTop = 2f, PaddingBottom = 2f };
            cell.AddElement(new Paragraph(title, FONT_BOLD) { Leading = 10f });

            bool showSignature = false;
            if (targetRole == "Inspector") showSignature = true;
            if (targetRole == "Engineer" && (status == "PENDING_MANAGER" || status == "APPROVED")) showSignature = true;
            if (targetRole == "Manager" && status == "APPROVED") showSignature = true;

            if (showSignature && !string.IsNullOrEmpty(name))
            {
                PdfPTable inner = new PdfPTable(2);
                inner.WidthPercentage = 100;
                inner.SetWidths(new float[] { 1.5f, 8.5f });
                inner.AddCell(new PdfPCell(new Phrase("X", new Font(BASE_HANDWRITING, 9, Font.NORMAL, new BaseColor(0, 85, 165)))) { Border = Rectangle.NO_BORDER, PaddingTop = 5f });
                PdfPCell nameCell = new PdfPCell() { Border = Rectangle.NO_BORDER };
                Paragraph pName = new Paragraph(name, FONT_HANDWRITING);
                pName.Leading = 11f;
                nameCell.AddElement(pName);
                LineSeparator line = new LineSeparator(0.5f, 100, new BaseColor(0, 85, 165), Element.ALIGN_LEFT, -1f);
                nameCell.AddElement(new Chunk(line));
                Paragraph pDate = new Paragraph($"Date: {date?.ToString("dd-MMM-yyyy")}", FONT_NORMAL);
                pDate.Leading = 10f;
                nameCell.AddElement(pDate);
                Paragraph pSigned = new Paragraph($"Digitally Signed: {date?.ToString("dd-MMM-yy HH:mm")}", FONT_VERIFICATION);
                pSigned.Leading = 7f;
                nameCell.AddElement(pSigned);

                inner.AddCell(nameCell);
                cell.AddElement(inner);
            }
            else
            {
                Paragraph pEmpty = new Paragraph("\n________________\n(Pending Approval)", FONT_NORMAL);
                pEmpty.Leading = 10f;
                cell.AddElement(pEmpty);
            }

            return cell;
        }

        private void AddEmptyRow(PdfPTable table, int colCount, float height)
        {
            table.AddCell(new PdfPCell(new Phrase(" ")) { FixedHeight = height, Border = 0, Colspan = colCount });
        }
        #endregion
    }

    public class PdfFooterEvent : PdfPageEventHelper
    {
        public override void OnEndPage(PdfWriter writer, Document document)
        {
            PdfContentByte cb = writer.DirectContent;
            BaseFont bf = BaseFont.CreateFont(BaseFont.HELVETICA, BaseFont.CP1252, BaseFont.NOT_EMBEDDED);
            cb.BeginText();
            cb.SetFontAndSize(bf, 7);
            float x = 20f; float y = 20f;
            float w = document.PageSize.Width - 20f;
            cb.ShowTextAligned(PdfContentByte.ALIGN_LEFT, "F-AD-ENG-06 Rev. D", x, y + 10, 0);
            cb.ShowTextAligned(PdfContentByte.ALIGN_LEFT, "Form Originator: Hendri Juliandi", x, y, 0);
            cb.ShowTextAligned(PdfContentByte.ALIGN_RIGHT, "Form Effective Date: 11-Jun-2025", w, y, 0);
            cb.EndText();
        }
    }
}
