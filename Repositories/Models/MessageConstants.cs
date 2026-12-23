using System;

namespace Repositories.Models
{
    public static class MessageConstants
    {
        #region Variable Declaration

        public const string UnexpectedServerCondition = "The request could not be completed at this moment because of a temporary service interruption. Please refresh the page and try again.";

        public const string ValidationSummaryError = "Please review the highlighted fields and enter the required details in the accepted format.";

        public const string RateLimitExceeded = "Too many requests were received from your session in a short period. Please wait 1 minute and try again.";

        public const string UnauthorizedAccess = "Your session has expired or you are not signed in. Please sign in with your Email address and password to continue.";

        public const string ForbiddenAccess = "Your account role does not have permission to perform this action. Please contact a fleet administrator if you need access.";

        public const string HealthCheckSuccess = "The RideNow platform services and database connection are operating normally.";

        public const string RequiredFullName = "Please enter your full name.";

        public const string LengthFullName = "The full name must be between 2 and 100 characters.";

        public const string RequiredEmailAddress = "Please enter your Email address.";

        public const string FormatEmailAddress = "Please enter a valid Email address (for example, name@example.com).";

        public const string LengthEmailAddress = "The Email address must be between 5 and 150 characters.";

        public const string DuplicateEmailAddress = "This Email address is already registered with an existing account. Please sign in or use a different Email address.";

        public const string RequiredPassword = "Please enter your password.";

        public const string FormatPassword = "The password must be between 8 and 64 characters and include at least 1 uppercase letter, 1 lowercase letter, 1 digit, and 1 special character.";

        public const string PasswordConfirmMismatch = "The confirmation password does not match the new password. Please enter the same password in both fields.";

        public const string CurrentPasswordIncorrect = "The current password entered does not match our records. Please enter your existing password and try again.";

        public const string RequiredMobileNumber = "Please enter your mobile number.";

        public const string FormatMobileNumber = "Please enter a valid 10-digit Indian mobile number starting with 6, 7, 8, or 9 (for example, 9876543210).";

        public const string RequiredPinCode = "Please enter the PIN number.";

        public const string FormatPinCode = "Please enter a valid 6-digit Gujarat PIN number (for example, 395007).";

        public const string FormatDrivingLicense = "Please enter a valid 15-character Indian driving license number (for example, GJ0520180012345).";

        public const string LicenseExpiredForTrip = "Your driving license expires before the scheduled return date. Please renew your driving license or choose an earlier return date.";

        public const string MinimumDriverAgeNotMet = "Drivers must be at least 21 years old at the time of pickup to rent a vehicle. Please verify your date of birth in your profile.";

        public const string LoginCredentialsMismatch = "The Email address or password entered does not match an active account. Please verify your credentials and try again.";

        public const string AccountLockedOut = "Your account is temporarily locked after 5 unsuccessful sign-in attempts. Please wait 15 minutes before trying again.";

        public const string AccountInactive = "Your account is currently deactivated. Please contact customer support for assistance.";

        public const string RegisterSuccess = "Your account was created successfully.";

        public const string LoginSuccess = "You were signed in successfully.";

        public const string LogoutSuccess = "You were signed out successfully.";

        public const string TokenRefreshSuccess = "Your session token was refreshed successfully.";

        public const string TokenRefreshRejected = "Your session token is expired or was already used. Please sign in again to continue.";

        public const string OtpSentSuccess = "A 6-digit verification code was sent to your Email address. Please check your inbox and enter the code within 5 minutes.";

        public const string OtpVerifiedSuccess = "Your Email address was verified successfully.";

        public const string OtpFormatRequired = "Please enter the 6-digit verification code sent to your Email address.";

        public const string OtpMismatchOrExpired = "The verification code entered does not match or has expired after 5 minutes. Please request a new 6-digit code and try again.";

        public const string OtpMaxAttemptsReached = "You have reached the maximum of 3 verification attempts for this code. Please request a fresh 6-digit code to continue.";

        public const string OtpVerificationRequired = "Please verify your Email address using the 6-digit verification code before completing this action.";

        public const string PasswordResetSuccess = "Your password was reset successfully. Please sign in with your Email address and new password.";

        public const string ForgotPasswordAccountNotFound = "No active account matches this Email address. Please verify the Email address or create a new account.";

        public const string PdfInvoiceGeneratedSuccess = "Your GST tax invoice PDF was generated successfully.";

        public const string ProfileLoadedSuccess = "Your profile details were loaded successfully.";

        public const string ProfileUpdatedSuccess = "Your profile was updated successfully.";

        public const string PasswordUpdatedSuccess = "Your password was updated successfully.";

        public const string ProfilePhotoUpdatedSuccess = "Your profile photo was uploaded successfully.";

        public const string FileUploadMissing = "Please select an image file to upload (.jpg, .jpeg, .png, or .webp up to 5 MB).";

        public const string FileUploadSizeExceeded = "The selected image exceeds the maximum file size of 5 MB. Please choose an image smaller than 5 MB.";

        public const string FileUploadExtensionNotAllowed = "Only .jpg, .jpeg, .png, and .webp image files are accepted. Please select a supported image file.";

        public const string FileUploadSignatureMismatch = "The uploaded file content does not match a supported image format (.jpg, .jpeg, .png, or .webp). Please select an original image file.";

        public const string CategoryListLoaded = "The vehicle categories were loaded successfully.";

        public const string CategorySavedSuccess = "The vehicle category was saved successfully.";

        public const string CategoryUpdatedSuccess = "The vehicle category was updated successfully.";

        public const string CategoryDeletedSuccess = "The vehicle category was removed successfully.";

        public const string CategoryNotFound = "The requested vehicle category was not found. Please refresh the list and select an active category.";

        public const string LocationListLoaded = "The pickup locations were loaded successfully.";

        public const string LocationSavedSuccess = "The pickup location was saved successfully.";

        public const string LocationUpdatedSuccess = "The pickup location was updated successfully.";

        public const string LocationDeletedSuccess = "The pickup location was removed successfully.";

        public const string LocationNotFound = "The requested pickup location was not found. Please select an active Gujarat hub.";

        public const string RequiredRegistrationPlate = "Please enter the vehicle registration number.";

        public const string FormatRegistrationPlate = "Please enter a valid Indian registration number in the format GJ-05-AB-1234.";

        public const string DuplicateRegistrationPlate = "A vehicle with this registration number already exists in the fleet after Dedupe verification. Please enter a unique registration number.";

        public const string VehicleListLoaded = "The vehicle inventory was loaded successfully.";

        public const string VehicleDetailsLoaded = "The vehicle specifications were loaded successfully.";

        public const string VehicleSavedSuccess = "The vehicle was added to the fleet successfully.";

        public const string VehicleUpdatedSuccess = "The vehicle details were updated successfully.";

        public const string VehicleDeletedSuccess = "The vehicle was retired from active inventory successfully.";

        public const string VehicleImageUploadedSuccess = "The vehicle gallery image was uploaded successfully.";

        public const string VehicleNotFound = "The requested vehicle was not found in the active fleet. Please return to the catalog and choose another vehicle.";

        public const string SearchResultsLoaded = "Matching vehicles were loaded successfully.";

        public const string PriceQuoteCalculated = "The rental price quote and GST breakdown were calculated successfully.";

        public const string PricingRuleSavedSuccess = "The pricing rule was saved successfully.";

        public const string PricingRuleUpdatedSuccess = "The pricing rule was updated successfully.";

        public const string RateCardUpdatedSuccess = "The category rate card was updated successfully.";

        public const string PromotionSavedSuccess = "The promotional offer was saved successfully.";

        public const string PromotionNotApplicable = "The promotional code entered is expired, has reached its usage limit, or does not meet the minimum booking amount. Please remove the code or choose a qualifying rental.";

        public const string PolicyListLoaded = "The rental policies were loaded successfully.";

        public const string PolicyUpdatedSuccess = "The rental policy was updated successfully.";

        public const string BookingDatesOutOfOrder = "The return date and time must be later than the pickup date and time. Please select a return time at least 1 hour after pickup.";

        public const string BookingPickupInPast = "The pickup date and time cannot be in the past. Please choose a future pickup date and time.";

        public const string BookingDurationExceeded = "A single reservation cannot exceed 90 days. Please select a return date within 90 days of pickup.";

        public const string BookingHoldAcquired = "The vehicle is reserved for you for the next 10 minutes while you complete checkout.";

        public const string BookingSlotHeldByAnother = "This vehicle is currently being checked out by another customer for the selected dates. Please wait 10 minutes or choose another vehicle.";

        public const string BookingSlotUnavailable = "This vehicle is already booked for the selected pickup and return window (including the 60-minute turnaround buffer). Please select different dates or another vehicle.";

        public const string BookingHourlyRateLimit = "You have reached the maximum number of booking attempts allowed per hour. Please wait before placing another reservation.";

        public const string BookingCreatedSuccess = "Your vehicle reservation was created successfully. Please complete payment to confirm your booking.";

        public const string BookingConfirmedSuccess = "Your payment was processed and your booking was confirmed successfully.";

        public const string BookingCancelledSuccess = "Your booking was cancelled successfully and any applicable refund was initiated.";

        public const string BookingExtendedSuccess = "Your booking return date was extended successfully.";

        public const string BookingNotFound = "The requested booking record was not found under your account. Please check your bookings list.";

        public const string BookingCannotCancelStatus = "Only pending or confirmed bookings can be cancelled. Active or completed trips cannot be cancelled online.";

        public const string PaymentCardNumberFormat = "Please enter a valid 13-to-19 digit card number that passes the standard checksum check.";

        public const string PaymentCardExpiryFormat = "Please enter a valid future card expiry date in the format MM/YY.";

        public const string PaymentCvvFormat = "Please enter a valid 3-or-4 digit card security code.";

        public const string PaymentUpiFormat = "Please enter a valid UPI ID in the format username@bank (for example, aarav@okaxis).";

        public const string PaymentIdempotentDuplicate = "This payment request was already processed for your booking. Your receipt is ready to view.";

        public const string PaymentReceiptLoaded = "The tax invoice and payment receipt were loaded successfully.";

        public const string MaintenanceListLoaded = "The maintenance schedules and service records were loaded successfully.";

        public const string MaintenanceScheduledSuccess = "The vehicle maintenance job was scheduled successfully.";

        public const string MaintenanceCompletedSuccess = "The maintenance job was marked as completed and the vehicle is available for booking.";

        public const string InspectionListLoaded = "The vehicle inspection and damage logs were loaded successfully.";

        public const string InspectionSavedSuccess = "The vehicle inspection report was recorded successfully.";

        public const string FleetTelemetryLoaded = "Live fleet positions and telemetry metrics were loaded successfully.";

        public const string FleetAlertSimulated = "The simulated fleet telemetry alert was published to the notification center successfully.";

        public const string NotificationListLoaded = "Your notifications were loaded successfully.";

        public const string NotificationMarkedRead = "The notification was marked as read successfully.";

        public const string ReviewListLoaded = "Customer reviews for this vehicle were loaded successfully.";

        public const string ReviewSubmittedSuccess = "Thank you! Your vehicle rating and review were submitted successfully.";

        public const string ReviewNotEligible = "Reviews can only be submitted for completed bookings under your account.";

        public const string ReviewAlreadySubmitted = "A review has already been submitted for this booking.";

        public const string AiForecastLoaded = "The 14-day fleet demand forecast was generated successfully.";

        public const string AiRecommendationGenerated = "The AI dynamic pricing recommendation was generated successfully.";

        public const string AiRecommendationAccepted = "The AI pricing recommendation was accepted and applied to active pricing rules successfully.";

        public const string AiRecommendationRejected = "The AI pricing recommendation was marked as rejected.";

        public const string DashboardSummaryLoaded = "The executive KPI dashboard metrics were loaded successfully.";

        public const string ReportDataLoaded = "The analytical report data was loaded successfully.";

        public const string AuditLogListLoaded = "The system audit trail was loaded successfully.";

        #endregion
    }
}