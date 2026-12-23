using System;
using System.Globalization;
using System.Text.RegularExpressions;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Repositories.Models;

namespace API.Services
{
    public class PdfInvoiceService : IPdfInvoiceService
    {
        #region Variable Declaration

        private const string ColorPrimary = "#B94A26";
        private const string ColorSecondary = "#3E513C";
        private const string ColorAccent = "#D68C2A";
        private const string ColorPaper = "#F5EFE4";
        private const string ColorPaper2 = "#E8DEC9";
        private const string ColorInk = "#222018";
        private const string ColorInk2 = "#575243";
        private const string ColorBorder = "#D2C6B0";
        private const string ColorSuccess = "#3D6B4A";

        private static readonly CultureInfo IndiaCulture = new CultureInfo("en-IN");

        #endregion

        #region Common

        static PdfInvoiceService()
        {
            QuestPDF.Settings.License = LicenseType.Community;
        }

        #endregion

        #region Functions

        public byte[] GenerateGstInvoicePdf(Payment receipt)
        {
            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(32);
                    page.PageColor("#FFFFFF");
                    page.DefaultTextStyle(style => style.FontSize(9.5f).FontColor(ColorInk));

                    page.Header().Element(c => ComposeHeader(c, receipt));
                    page.Content().PaddingVertical(14).Element(c => ComposeContent(c, receipt));
                    page.Footer().Element(c => ComposeFooter(c, receipt));
                });
            });

            return document.GeneratePdf();
        }

        public string BuildInvoiceFileName(Payment receipt)
        {
            var rawNumber = string.IsNullOrWhiteSpace(receipt.CInvoiceNumber)
                ? $"INV-RN-{DateTime.UtcNow:yyyyMM}-{receipt.CBookingId:D5}"
                : receipt.CInvoiceNumber.Trim();

            var safeName = Regex.Replace(rawNumber, @"[^A-Za-z0-9\-_]", "_");
            return $"{safeName}.pdf";
        }

        private static void ComposeHeader(IContainer container, Payment receipt)
        {
            var invoiceNo = string.IsNullOrWhiteSpace(receipt.CInvoiceNumber)
                ? $"INV-RN-{receipt.CBookingId:D5}"
                : receipt.CInvoiceNumber;
            var bookingRef = string.IsNullOrWhiteSpace(receipt.BookingReference)
                ? $"RN-{receipt.CBookingId:D5}"
                : receipt.BookingReference;
            var paidDate = receipt.CPaidAt.ToLocalTime().ToString("dd MMM yyyy, hh:mm tt", IndiaCulture);
            var statusText = string.IsNullOrWhiteSpace(receipt.CStatus) ? "Completed" : receipt.CStatus;

            container.Background(ColorPrimary).Padding(18).Row(row =>
            {
                row.RelativeItem(3).Column(col =>
                {
                    col.Spacing(3);
                    col.Item().Text("RideNow Mobility Pvt. Ltd.").FontSize(17).Bold().FontColor(ColorPaper);
                    col.Item().Text("RideNow Fleet HQ, VIP Road, Vesu, Surat, Gujarat 395007").FontSize(8.5f).FontColor(ColorPaper2);
                    col.Item().Text("GSTIN: 24AAAAA0000A1Z5  |  SAC: 996601  |  State: 24-Gujarat").FontSize(8.5f).SemiBold().FontColor(ColorPaper);
                });

                row.RelativeItem(2).AlignRight().Column(col =>
                {
                    col.Spacing(3);
                    col.Item().AlignRight().Background(ColorAccent).PaddingVertical(3).PaddingHorizontal(8)
                        .Text("RULE 46 GST TAX INVOICE").FontSize(8).Bold().FontColor(ColorInk);
                    col.Item().AlignRight().Text(invoiceNo).FontSize(12).Bold().FontColor(ColorPaper);
                    col.Item().AlignRight().Text($"Booking Ref: {bookingRef}").FontSize(8.5f).FontColor(ColorPaper2);
                    col.Item().AlignRight().Text($"Issued: {paidDate}  |  Status: {statusText}").FontSize(8).FontColor(ColorPaper2);
                });
            });
        }

        private static void ComposeContent(IContainer container, Payment receipt)
        {
            var baseRate = receipt.BaseRate;
            var extras = receipt.ExtrasAmount;
            var discount = receipt.DiscountAmount;
            var taxable = Math.Max(0m, (baseRate + extras) - discount);
            var cgst = receipt.CCgstAmount;
            var sgst = receipt.CSgstAmount;
            var deposit = receipt.DepositAmount;
            var total = receipt.CAmount > 0m ? receipt.CAmount : (taxable + cgst + sgst + deposit);

            var cleanInstrument = (receipt.CPaymentMethodDetail ?? "Verified Instrument")
                .Replace("\u00e2\u20ac\u00a2", "*")
                .Replace("\u2022", "*");

            var pickupWindow = receipt.PickupTimestamp.HasValue
                ? receipt.PickupTimestamp.Value.ToLocalTime().ToString("dd MMM yyyy, hh:mm tt", IndiaCulture)
                : "-";
            var returnWindow = receipt.ReturnTimestamp.HasValue
                ? receipt.ReturnTimestamp.Value.ToLocalTime().ToString("dd MMM yyyy, hh:mm tt", IndiaCulture)
                : "-";

            container.Column(col =>
            {
                col.Spacing(14);

                col.Item().Row(row =>
                {
                    row.Spacing(14);

                    row.RelativeItem().Border(1).BorderColor(ColorBorder).Background("#FCF9F3").Padding(12).Column(left =>
                    {
                        left.Spacing(3);
                        left.Item().Text("BILLED TO (REGISTERED DRIVER)").FontSize(8).Bold().FontColor(ColorSecondary);
                        left.Item().Text(receipt.CustomerName ?? "Registered Driver").FontSize(11).Bold();
                        left.Item().Text(receipt.CustomerEmail ?? "-").FontSize(8.5f).FontColor(ColorInk2);
                        left.Item().PaddingTop(4).Text($"Gateway: {receipt.CGateway ?? "UPI"}").FontSize(8.5f);
                        left.Item().Text($"Instrument: {cleanInstrument}").FontSize(8.5f);
                        left.Item().Text($"Token: {receipt.CGatewayToken ?? "-"}").FontSize(8).FontColor(ColorInk2);
                    });

                    row.RelativeItem().Border(1).BorderColor(ColorBorder).Background("#FCF9F3").Padding(12).Column(right =>
                    {
                        right.Spacing(3);
                        right.Item().Text("ALLOCATED VEHICLE & SCHEDULE").FontSize(8).Bold().FontColor(ColorSecondary);
                        right.Item().Text(receipt.VehicleTitle ?? "RideNow Fleet Vehicle").FontSize(11).Bold();
                        right.Item().Text($"Registration: {receipt.RegistrationNumber ?? "-"}").FontSize(8.5f).SemiBold().FontColor(ColorInk2);
                        right.Item().PaddingTop(4).Text($"Pickup Hub: {receipt.PickupLocationName ?? "-"}").FontSize(8.5f);
                        right.Item().Text($"Return Hub: {receipt.ReturnLocationName ?? "-"}").FontSize(8.5f);
                        right.Item().Text($"Trip: {pickupWindow} to {returnWindow}").FontSize(8).FontColor(ColorInk2);
                    });
                });

                col.Item().Text("Itemized Rental & 18% GST Tax Breakdown").FontSize(11).Bold().FontColor(ColorPrimary);

                col.Item().Border(1).BorderColor(ColorBorder).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(5);
                        columns.ConstantColumn(80);
                        columns.ConstantColumn(115);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Background(ColorPaper2).BorderBottom(1).BorderColor(ColorBorder).Padding(8)
                            .Text("Description").Bold().FontSize(9);
                        header.Cell().Background(ColorPaper2).BorderBottom(1).BorderColor(ColorBorder).Padding(8).AlignCenter()
                            .Text("SAC / Rate").Bold().FontSize(9);
                        header.Cell().Background(ColorPaper2).BorderBottom(1).BorderColor(ColorBorder).Padding(8).AlignRight()
                            .Text("Amount (INR)").Bold().FontSize(9);
                    });

                    AddLineItem(table, "Adjusted Base Vehicle Rental", "Includes seasonal/weekend multiplier & daily km allowance", "996601", FormatInr(baseRate), false);
                    AddLineItem(table, "Add-On Protection & Extras", "Zero-Dep Shield, Child Safety Seat, or Highway Concierge", "996601", FormatInr(extras), false);
                    AddLineItem(table, "Promotional Offer Discount", "Applied prior to 18% GST computation", "PROMO", $"- {FormatInr(discount)}", false);
                    AddLineItem(table, "Net Taxable Rental Value", string.Empty, "TAXABLE", FormatInr(taxable), true);
                    AddLineItem(table, "Central Goods and Services Tax (CGST @ 9%)", string.Empty, "9.00%", FormatInr(cgst), false);
                    AddLineItem(table, "Gujarat State Goods and Services Tax (SGST @ 9%)", string.Empty, "9.00%", FormatInr(sgst), false);
                    AddLineItem(table, "Refundable Security Deposit", "Exempt from GST; refunded after damage-free check-in", "EXEMPT", FormatInr(deposit), false);

                    table.Cell().ColumnSpan(2).Background(ColorPrimary).Padding(10).AlignRight()
                        .Text("TOTAL INVOICE AMOUNT").FontSize(10.5f).Bold().FontColor(ColorPaper);
                    table.Cell().Background(ColorPrimary).Padding(10).AlignRight()
                        .Text(FormatInr(total)).FontSize(11).Bold().FontColor(ColorPaper);
                });

                col.Item().Background(ColorPaper).Border(1).BorderColor(ColorBorder).Padding(10).Row(noteRow =>
                {
                    noteRow.RelativeItem().Column(noteCol =>
                    {
                        noteCol.Spacing(2);
                        noteCol.Item().Text("Tax & Refund Policy Declaration").FontSize(8.5f).Bold().FontColor(ColorSecondary);
                        noteCol.Item().Text("1. Security deposit is held exempt from GST and refunded upon vehicle check-in inspection.").FontSize(8).FontColor(ColorInk2);
                        noteCol.Item().Text("2. Free cancellation applies 24+ hours prior to pickup; standard policy fee applies inside 24 hours.").FontSize(8).FontColor(ColorInk2);
                        noteCol.Item().Text("3. Computer-generated invoice under Rule 46 of the CGST Rules. No physical signature required.").FontSize(8).FontColor(ColorInk2);
                    });

                    noteRow.ConstantItem(110).AlignMiddle().AlignRight().Column(stampCol =>
                    {
                        stampCol.Item().AlignRight().Background(ColorSuccess).PaddingVertical(4).PaddingHorizontal(8)
                            .Text("VERIFIED PAID").FontSize(8).Bold().FontColor(ColorPaper);
                    });
                });
            });
        }

        private static void AddLineItem(
            TableDescriptor table,
            string title,
            string subtitle,
            string sacCode,
            string formattedAmount,
            bool isHighlighted)
        {
            var bgColor = isHighlighted ? ColorPaper : "#FFFFFF";

            table.Cell().Background(bgColor).BorderBottom(1).BorderColor(ColorBorder).PaddingVertical(6).PaddingHorizontal(8).Column(c =>
            {
                if (isHighlighted)
                {
                    c.Item().Text(title).Bold().FontSize(9.5f);
                }
                else
                {
                    c.Item().Text(title).SemiBold().FontSize(9);
                }

                if (!string.IsNullOrWhiteSpace(subtitle))
                {
                    c.Item().Text(subtitle).FontSize(7.5f).FontColor(ColorInk2);
                }
            });

            table.Cell().Background(bgColor).BorderBottom(1).BorderColor(ColorBorder).PaddingVertical(6).PaddingHorizontal(8).AlignCenter().AlignMiddle()
                .Text(sacCode).FontSize(8.5f).FontColor(ColorInk2);

            if (isHighlighted)
            {
                table.Cell().Background(bgColor).BorderBottom(1).BorderColor(ColorBorder).PaddingVertical(6).PaddingHorizontal(8).AlignRight().AlignMiddle()
                    .Text(formattedAmount).Bold().FontSize(9.5f);
            }
            else
            {
                table.Cell().Background(bgColor).BorderBottom(1).BorderColor(ColorBorder).PaddingVertical(6).PaddingHorizontal(8).AlignRight().AlignMiddle()
                    .Text(formattedAmount).FontSize(9);
            }
        }

        private static void ComposeFooter(IContainer container, Payment receipt)
        {
            container.BorderTop(1).BorderColor(ColorBorder).PaddingTop(6).Row(row =>
            {
                row.RelativeItem().Text($"Idempotency Ref: {receipt.CIdempotencyKey ?? "-"}  |  RideNow Gujarat Fleet Systems")
                    .FontSize(7.5f).FontColor(ColorInk2);
                row.ConstantItem(90).AlignRight().Text(text =>
                {
                    text.DefaultTextStyle(s => s.FontSize(7.5f).FontColor(ColorInk2));
                    text.Span("Page ");
                    text.CurrentPageNumber();
                    text.Span(" of ");
                    text.TotalPages();
                });
            });
        }

        private static string FormatInr(decimal amount)
        {
            return $"INR {amount.ToString("N2", IndiaCulture)}";
        }

        #endregion
    }
}