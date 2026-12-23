using System;

namespace Repositories.Models
{
    public class PriceQuoteResult
    {
        #region Variable Declaration

        public decimal CDurationHours { get; set; }

        public int CDurationDays { get; set; }

        public decimal CBaseRate { get; set; }

        public decimal CAppliedMultiplier { get; set; } = 1.00m;

        public decimal CAdjustedBaseRate { get; set; }

        public decimal CExtrasAmount { get; set; }

        public int? CPromotionId { get; set; }

        public decimal CDiscountAmount { get; set; }

        public decimal CTaxableAmount { get; set; }

        public decimal CCgstAmount { get; set; }

        public decimal CSgstAmount { get; set; }

        public decimal CGstAmount { get; set; }

        public decimal CDepositAmount { get; set; }

        public decimal CTotalAmount { get; set; }

        public DateTime CBlockEnd { get; set; }

        #endregion
    }
}