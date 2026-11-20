using System.Security.Claims;
using HTFLMS.Data;
using HTFLMS.Data.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HTFLMS.Controllers.Api
{
    [Authorize]
    [ApiController]
    [Route("api/student/certificates")]
    public class StudentCertificateController
        : ControllerBase
    {
        private readonly IUnitOfWork unitOfWork;
        private readonly ApplicationDbContext context;
        private readonly IMailService mailService;
        private readonly ILogger<StudentCertificateController>
            logger;

        public StudentCertificateController(
            IUnitOfWork unitOfWork,
            ApplicationDbContext context,
            IMailService mailService,
            ILogger<StudentCertificateController> logger)
        {
            this.unitOfWork =
                unitOfWork;

            this.context =
                context;

            this.mailService =
                mailService;

            this.logger =
                logger;
        }

        // =========================================
        // GET CERTIFICATES
        // =========================================

        [HttpGet]
        public async Task<IActionResult> GetCertificates()
        {
            var studentId =
                GetCurrentUserId();

            if (studentId <= 0)
            {
                return Unauthorized(new
                {
                    success = false,
                    message =
                        "User is not logged in."
                });
            }

            var certificates =
                await unitOfWork
                    .StudentCertificateService
                    .GetCertificatesAsync(
                        studentId);

            return Ok(new
            {
                success = true,
                data = certificates
            });
        }

        // =========================================
        // APPLY / RE-APPLY
        // =========================================

        [HttpPost("apply/{courseId:int}")]
        public async Task<IActionResult> Apply(
            int courseId)
        {
            var studentId =
                GetCurrentUserId();

            if (studentId <= 0)
            {
                return Unauthorized(new
                {
                    success = false,
                    message =
                        "User is not logged in."
                });
            }

            // Check previous status BEFORE creating
            // the new request.
            var previousRequest =
                await context.CertificateRequests
                    .AsNoTracking()
                    .Where(x =>
                        x.StudentId == studentId &&
                        x.CourseId == courseId)
                    .OrderByDescending(
                        x => x.RequestedAt)
                    .ThenByDescending(
                        x => x.Id)
                    .FirstOrDefaultAsync();

            var isReapplication =
                previousRequest != null &&
                previousRequest.Status.Equals(
                    "Rejected",
                    StringComparison.OrdinalIgnoreCase);

            var result =
                await unitOfWork
                    .StudentCertificateService
                    .ApplyAsync(
                        studentId,
                        courseId);

            if (!result.Success)
            {
                return BadRequest(new
                {
                    success = false,
                    message = result.Message
                });
            }

            await SendCertificateRequestNotificationsAsync(
                studentId,
                courseId,
                isReapplication);

            return Ok(new
            {
                success = true,
                message = result.Message
            });
        }

        // =========================================
        // CERTIFICATE DETAIL
        // =========================================

        [HttpGet("{certificateRequestId:int}")]
        public async Task<IActionResult>
            GetCertificateDetail(
                int certificateRequestId)
        {
            var studentId =
                GetCurrentUserId();

            if (studentId <= 0)
            {
                return Unauthorized(new
                {
                    success = false,
                    message =
                        "User is not logged in."
                });
            }

            var certificate =
                await unitOfWork
                    .StudentCertificateService
                    .GetCertificateDetailAsync(
                        studentId,
                        certificateRequestId);

            if (certificate == null)
            {
                return NotFound(new
                {
                    success = false,
                    message =
                        "Certificate was not found."
                });
            }

            return Ok(new
            {
                success = true,
                data = certificate
            });
        }

        // =========================================
        // REQUEST NOTIFICATIONS
        // =========================================

        private async Task
            SendCertificateRequestNotificationsAsync(
                int studentId,
                int courseId,
                bool isReapplication)
        {
            try
            {
                var student =
                    await context.Users
                        .AsNoTracking()
                        .FirstOrDefaultAsync(x =>
                            x.Id == studentId);

                var course =
                    await context.Courses
                        .AsNoTracking()
                        .FirstOrDefaultAsync(x =>
                            x.Id == courseId);

                if (student == null ||
                    course == null)
                {
                    return;
                }

                var studentName =
                    string.IsNullOrWhiteSpace(
                        student.Name)
                        ? student.Email
                        : student.Name;

                var notificationTitle =
                    isReapplication
                        ? "Certificate Re-Application"
                        : "New Certificate Request";

                var notificationMessage =
                    isReapplication
                        ? $"{studentName} has re-applied for the certificate of {course.Title}."
                        : $"{studentName} has applied for the certificate of {course.Title}.";

                // =================================
                // TRAINER
                // =================================

                if (course.TrainerId > 0)
                {
                    try
                    {
                        await unitOfWork
                            .NotificationService
                            .CreateAsync(
                                course.TrainerId,
                                notificationTitle,
                                notificationMessage,
                                "Certificate",
                                "/Trainer/Certificates");
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(
                            ex,
                            "Trainer certificate request notification failed. StudentId: {StudentId}, CourseId: {CourseId}, TrainerId: {TrainerId}",
                            studentId,
                            courseId,
                            course.TrainerId);
                    }

                    var trainer =
                        await context.Users
                            .AsNoTracking()
                            .FirstOrDefaultAsync(x =>
                                x.Id ==
                                course.TrainerId &&
                                x.IsActive);

                    if (trainer != null &&
                        !string.IsNullOrWhiteSpace(
                            trainer.Email))
                    {
                        try
                        {
                            await mailService
                                .SendCertificateRequestEmailAsync(
                                    trainer.Email,
                                    GetRecipientName(
                                        trainer.Name,
                                        "Trainer"),
                                    studentName,
                                    course.Title,
                                    isReapplication);
                        }
                        catch (Exception ex)
                        {
                            logger.LogError(
                                ex,
                                "Trainer certificate request email failed. StudentId: {StudentId}, CourseId: {CourseId}, TrainerId: {TrainerId}",
                                studentId,
                                courseId,
                                course.TrainerId);
                        }
                    }
                }

                // =================================
                // ADMINS
                // =================================

                var admins =
                    await context.Users
                        .AsNoTracking()
                        .Where(x =>
                            x.IsActive &&
                            x.MemberType != null &&
                            x.MemberType.ToLower() ==
                                "admin")
                        .ToListAsync();

                foreach (var admin in admins)
                {
                    try
                    {
                        await unitOfWork
                            .NotificationService
                            .CreateAsync(
                                admin.Id,
                                notificationTitle,
                                notificationMessage,
                                "Certificate",
                                "/Admin/Certificates");
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(
                            ex,
                            "Admin certificate request notification failed. StudentId: {StudentId}, CourseId: {CourseId}, AdminId: {AdminId}",
                            studentId,
                            courseId,
                            admin.Id);
                    }

                    if (string.IsNullOrWhiteSpace(
                        admin.Email))
                    {
                        continue;
                    }

                    try
                    {
                        await mailService
                            .SendCertificateRequestEmailAsync(
                                admin.Email,
                                GetRecipientName(
                                    admin.Name,
                                    "Admin"),
                                studentName,
                                course.Title,
                                isReapplication);
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(
                            ex,
                            "Admin certificate request email failed. StudentId: {StudentId}, CourseId: {CourseId}, AdminId: {AdminId}",
                            studentId,
                            courseId,
                            admin.Id);
                    }
                }
            }
            catch (Exception ex)
            {
                // Notification/email failure must NOT
                // fail certificate application.
                logger.LogError(
                    ex,
                    "Certificate request notification process failed. StudentId: {StudentId}, CourseId: {CourseId}",
                    studentId,
                    courseId);
            }
        }

        // =========================================
        // HELPERS
        // =========================================

        private static string GetRecipientName(
            string? name,
            string fallback)
        {
            return string.IsNullOrWhiteSpace(
                name)
                ? fallback
                : name.Trim();
        }

        private int GetCurrentUserId()
        {
            var claimValue =
                User.FindFirstValue(
                    ClaimTypes.NameIdentifier)
                ??
                User.FindFirstValue(
                    "UserId");

            return int.TryParse(
                claimValue,
                out var userId)
                    ? userId
                    : 0;
        }
    }
}