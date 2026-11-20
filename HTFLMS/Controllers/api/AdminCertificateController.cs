using HTFLMS.Data;
using HTFLMS.Data.IServices;
using HTFLMS.Dtos.CertificateReview;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace HTFLMS.Controllers.api
{
    [Route("api/admin/certificates")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class AdminCertificateController : ControllerBase
    {
        private readonly IUnitOfWork uow;
        private readonly ApplicationDbContext context;
        private readonly IMailService mailService;
        private readonly ILogger<AdminCertificateController> logger;

        public AdminCertificateController(
            IUnitOfWork uow,
            ApplicationDbContext context,
            IMailService mailService,
            ILogger<AdminCertificateController> logger)
        {
            this.uow = uow;
            this.context = context;
            this.mailService = mailService;
            this.logger = logger;
        }

        // =========================================
        // REVIEW
        // =========================================

        [HttpGet("review")]
        public async Task<IActionResult> GetReview(
            [FromQuery] int? courseId,
            [FromQuery] string? search,
            [FromQuery] string? status)
        {
            var adminId = GetLoggedInAdminId();

            if (adminId <= 0)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Admin login not found."
                });
            }

            var result =
                await uow.AdminCertificateService
                    .GetReviewAsync(
                        courseId,
                        search,
                        status);

            if (result == null)
            {
                return NotFound(new
                {
                    success = false,
                    message =
                        "Certificate review data was not found."
                });
            }

            return Ok(new
            {
                success = true,
                data = result
            });
        }

        // =========================================
        // APPROVE
        // =========================================

        [HttpPost("{certificateRequestId:int}/approve")]
        public async Task<IActionResult>
            ApproveCertificateRequest(
                int certificateRequestId)
        {
            var adminId = GetLoggedInAdminId();

            if (adminId <= 0)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Admin login not found."
                });
            }

            var result =
                await uow.AdminCertificateService
                    .ApproveRequestAsync(
                        adminId,
                        certificateRequestId);

            if (!result.Success)
            {
                return BadRequest(new
                {
                    success = false,
                    message = result.Message
                });
            }

            await NotifyStudentCertificateDecisionAsync(
                certificateRequestId,
                true);

            return Ok(new
            {
                success = true,
                message = result.Message
            });
        }

        // =========================================
        // REJECT
        // =========================================

        [HttpPost("{certificateRequestId:int}/reject")]
        public async Task<IActionResult>
            RejectCertificateRequest(
                int certificateRequestId)
        {
            var adminId = GetLoggedInAdminId();

            if (adminId <= 0)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Admin login not found."
                });
            }

            var result =
                await uow.AdminCertificateService
                    .RejectRequestAsync(
                        adminId,
                        certificateRequestId);

            if (!result.Success)
            {
                return BadRequest(new
                {
                    success = false,
                    message = result.Message
                });
            }

            await NotifyStudentCertificateDecisionAsync(
                certificateRequestId,
                false);

            return Ok(new
            {
                success = true,
                message = result.Message
            });
        }

        // =========================================
        // DELIVERY MODE
        // =========================================

        [HttpPut("enrollment/{enrollmentId:int}/delivery-mode")]
        public async Task<IActionResult> UpdateDeliveryMode(
            int enrollmentId,
            [FromBody] CertificateReviewDeliveryModeUpdateDto dto)
        {
            var adminId = GetLoggedInAdminId();

            if (adminId <= 0)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Admin login not found."
                });
            }

            if (!ModelState.IsValid)
            {
                return BadRequest(new
                {
                    success = false,
                    message =
                        "Delivery mode must be Online or Onsite."
                });
            }

            var result =
                await uow.AdminCertificateService
                    .UpdateDeliveryModeAsync(
                        adminId,
                        enrollmentId,
                        dto.DeliveryMode);

            if (!result.Success)
            {
                return BadRequest(new
                {
                    success = false,
                    message = result.Message
                });
            }

            return Ok(new
            {
                success = true,
                message = result.Message
            });
        }

        // =========================================
        // GENERATE CERTIFICATES
        // =========================================

        [HttpPost("course/{courseId:int}/generate")]
        public async Task<IActionResult> GenerateCertificates(
            int courseId)
        {
            var adminId = GetLoggedInAdminId();

            if (adminId <= 0)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Admin login not found."
                });
            }

            var result =
                await uow.AdminCertificateService
                    .GenerateCertificatesAsync(
                        adminId,
                        courseId);

            if (!result.Success)
            {
                return BadRequest(new
                {
                    success = false,
                    message = result.Message,
                    generatedCount = result.GeneratedCount,
                    skippedCount = result.SkippedCount,
                    errors = result.Errors
                });
            }

            // Notify only certificates created in this run.
            if (result.GeneratedCertificates != null &&
                result.GeneratedCertificates.Any())
            {
                await NotifyStudentsCertificatesReadyAsync(
                    result.GeneratedCertificates);
            }

            return Ok(new
            {
                success = true,
                message = result.Message,
                generatedCount = result.GeneratedCount,
                skippedCount = result.SkippedCount,
                generatedCertificates =
                    result.GeneratedCertificates
            });
        }

        // =========================================
        // APPROVE / REJECT NOTIFICATION
        // =========================================

        private async Task NotifyStudentCertificateDecisionAsync(
            int certificateRequestId,
            bool isApproved)
        {
            try
            {
                var request =
                    await context.CertificateRequests
                        .AsNoTracking()
                        .Include(x => x.Student)
                        .Include(x => x.Course)
                        .FirstOrDefaultAsync(x =>
                            x.Id == certificateRequestId);

                if (request == null ||
                    request.Student == null ||
                    request.Course == null)
                {
                    return;
                }

                var student = request.Student;
                var course = request.Course;

                var title =
                    isApproved
                        ? "Certificate Approved"
                        : "Certificate Request Rejected";

                var message =
                    isApproved
                        ? $"Your certificate for {course.Title} has been approved."
                        : $"Your certificate request for {course.Title} was rejected. Please complete your pending assignments/submissions and apply again.";

                try
                {
                    await uow.NotificationService.CreateAsync(
                        student.Id,
                        title,
                        message,
                        "Certificate",
                        "/Student/Certificates");
                }
                catch (Exception ex)
                {
                    logger.LogError(
                        ex,
                        "Student certificate decision notification failed. CertificateRequestId: {CertificateRequestId}, StudentId: {StudentId}",
                        certificateRequestId,
                        student.Id);
                }

                if (string.IsNullOrWhiteSpace(student.Email))
                    return;

                var studentName =
                    string.IsNullOrWhiteSpace(student.Name)
                        ? student.Email
                        : student.Name;

                try
                {
                    if (isApproved)
                    {
                        await mailService
                            .SendCertificateApprovedEmailAsync(
                                student.Email,
                                studentName,
                                course.Title);
                    }
                    else
                    {
                        await mailService
                            .SendCertificateRejectedEmailAsync(
                                student.Email,
                                studentName,
                                course.Title);
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(
                        ex,
                        "Student certificate decision email failed. CertificateRequestId: {CertificateRequestId}, StudentId: {StudentId}",
                        certificateRequestId,
                        student.Id);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Certificate decision notification process failed. CertificateRequestId: {CertificateRequestId}",
                    certificateRequestId);
            }
        }

        // =========================================
        // CERTIFICATE READY NOTIFICATIONS
        // =========================================

        private async Task NotifyStudentsCertificatesReadyAsync(
            IEnumerable<HTFLMS.Dtos.CertificateGeneration.CertificateGenerationItemDto>
                generatedCertificates)
        {
            foreach (var certificate in generatedCertificates)
            {
                try
                {
                    var student =
                        await context.Users
                            .AsNoTracking()
                            .FirstOrDefaultAsync(x =>
                                x.Id == certificate.StudentId);

                    if (student == null)
                        continue;

                    try
                    {
                        await uow.NotificationService.CreateAsync(
                            student.Id,
                            "Certificate Ready",
                            $"Your certificate for {certificate.CourseTitle} is ready. Certificate ID: {certificate.CertificateNumber}.",
                            "Certificate",
                            "/Student/Certificates");
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(
                            ex,
                            "Certificate ready notification failed. StudentId: {StudentId}, CertificateRequestId: {CertificateRequestId}",
                            certificate.StudentId,
                            certificate.CertificateRequestId);
                    }

                    if (string.IsNullOrWhiteSpace(student.Email))
                        continue;

                    var studentName =
                        string.IsNullOrWhiteSpace(student.Name)
                            ? student.Email
                            : student.Name;

                    try
                    {
                        await mailService
                            .SendCertificateReadyEmailAsync(
                                student.Email,
                                studentName,
                                certificate.CourseTitle,
                                certificate.CertificateNumber);
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(
                            ex,
                            "Certificate ready email failed. StudentId: {StudentId}, CertificateRequestId: {CertificateRequestId}",
                            certificate.StudentId,
                            certificate.CertificateRequestId);
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(
                        ex,
                        "Certificate ready notification process failed. StudentId: {StudentId}, CertificateRequestId: {CertificateRequestId}",
                        certificate.StudentId,
                        certificate.CertificateRequestId);
                }
            }
        }

        // =========================================
        // CURRENT ADMIN
        // =========================================

        private int GetLoggedInAdminId()
        {
            var adminIdClaim =
                User.FindFirstValue(ClaimTypes.NameIdentifier)
                ??
                User.FindFirstValue("UserId");

            if (string.IsNullOrWhiteSpace(adminIdClaim))
                return 0;

            return int.TryParse(
                adminIdClaim,
                out var adminId)
                    ? adminId
                    : 0;
        }
    }
}