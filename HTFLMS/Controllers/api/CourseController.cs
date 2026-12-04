using AutoMapper;
using HTFLMS.Data;
using HTFLMS.Data.IServices;
using HTFLMS.Dtos;
using HTFLMS.Errors;
using HTFLMS.Helpers;
using HTFLMS.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HTFLMS.Controllers.api
{
    [Route("api/[controller]")]
    [ApiController]
    public class CourseController : ControllerBase
    {
        private readonly IUnitOfWork uow;
        private readonly IMapper mapper;
        private readonly IWebHostEnvironment env;
        private readonly ApplicationDbContext context;
        private readonly IMailService mailService;
        private readonly ILogger<CourseController> logger;

        public CourseController(
            IUnitOfWork uow,
            IMapper mapper,
            IWebHostEnvironment env,
            ApplicationDbContext context,
            IMailService mailService,
            ILogger<CourseController> logger)
        {
            this.uow = uow;
            this.mapper = mapper;
            this.env = env;
            this.context = context;
            this.mailService = mailService;
            this.logger = logger;
        }


        // =========================================
        // CREATE
        // =========================================

        [HttpPost("create")]
        public async Task<IActionResult> Create(
            [FromForm] CourseDto dto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var dateValidationError =
                ValidateCourseDates(dto);

            if (dateValidationError != null)
            {
                return BadRequest(
                    new APIError(
                        400,
                        dateValidationError));
            }

            var course =
                mapper.Map<Course>(dto);

            course.BatchNumber =
                dto.BatchNumber;

            course.DurationText =
                dto.DurationText;

            course.CertificateIncluded =
                dto.CertificateIncluded;

            course.CreatedAt =
                DateTime.UtcNow;

            FileUploadHelper.ApplyCourseStatus(
                course,
                dto.Status);

            await FileUploadHelper
                .ReplaceFileIfUploadedAsync(
                    dto.ImageFile,
                    null,
                    "uploads/courses/images",
                    env,
                    path =>
                        course.CourseImagePath = path);

            await FileUploadHelper
                .ReplaceFileIfUploadedAsync(
                    dto.HandbookFile,
                    null,
                    "uploads/courses/handbooks",
                    env,
                    path =>
                        course.HandbookFilePath = path);

            uow.CourseService.Add(course);

            await uow.SaveAsync();

            if (IsCourseAvailable(course))
            {
                await NotifyStudentsCourseAvailableAsync(
                    course.Id);
            }

            return Ok(new
            {
                message =
                    "Course created successfully.",

                courseId =
                    course.Id
            });
        }


        // =========================================
        // TRAINER COURSES
        // =========================================

        [HttpGet]
        public async Task<IActionResult> GetCourses()
        {
            var email =
                User.Identity?.Name;

            if (string.IsNullOrWhiteSpace(email))
            {
                return Unauthorized(
                    new APIError(
                        401,
                        "User is not logged in."));
            }

            var trainer =
                await uow.UserService
                    .GetUserByEmailAsync(email);

            if (trainer == null)
            {
                return NotFound(
                    new APIError(
                        404,
                        "Logged-in trainer was not found."));
            }

            var courses =
                await uow.CourseService
                    .GetByTrainerIdAsync(
                        trainer.Id);

            var result =
                courses.Select(c => new
                {
                    c.Id,
                    c.Title,
                    c.Category,
                    c.Description,
                    c.HandbookFilePath,
                    c.CourseImagePath,
                    c.TrainerId,
                    c.IsPublished,
                    c.IsActive,
                    c.BatchStartDate,
                    c.BatchNumber,
                    c.DurationText,
                    c.BatchEndDate,
                    c.CertificateIncluded,
                    c.CreatedAt,

                    TotalStudents =
                        c.Enrollments == null
                            ? 0
                            : c.Enrollments.Count
                });

            return Ok(result);
        }


        // =========================================
        // GET ONE
        // =========================================

        [HttpGet("{id}")]
        public async Task<IActionResult> GetCourse(
            int id)
        {
            var course =
                await uow.CourseService
                    .GetByIdAsync(id);

            if (course == null)
            {
                return NotFound(
                    new APIError(
                        404,
                        "Course not found."));
            }

            return Ok(course);
        }


        // =========================================
        // EDIT
        // =========================================

        [HttpPut("edit/{id}")]
        public async Task<IActionResult> Edit(
            int id,
            [FromForm] CourseDto dto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var dateValidationError =
                ValidateCourseDates(dto);

            if (dateValidationError != null)
            {
                return BadRequest(
                    new APIError(
                        400,
                        dateValidationError));
            }

            var course =
                await uow.CourseService
                    .GetByIdAsync(id);

            if (course == null)
            {
                return NotFound(
                    new APIError(
                        404,
                        "Course not found."));
            }

            // Capture availability BEFORE
            // changing course status.
            var wasAvailable =
                IsCourseAvailable(course);

            course.Title =
                dto.Title;

            course.Category =
                dto.Category;

            course.Description =
                dto.Description;

            course.TrainerId =
                dto.TrainerId;

            course.BatchStartDate =
                dto.BatchStartDate;

            course.BatchEndDate =
                dto.BatchEndDate;

            course.BatchNumber =
                dto.BatchNumber;

            course.DurationText =
                dto.DurationText;

            course.CertificateIncluded =
                dto.CertificateIncluded;

            FileUploadHelper.ApplyCourseStatus(
                course,
                dto.Status);

            await FileUploadHelper
                .ReplaceFileIfUploadedAsync(
                    dto.ImageFile,
                    course.CourseImagePath,
                    "uploads/courses/images",
                    env,
                    path =>
                        course.CourseImagePath = path);

            await FileUploadHelper
                .ReplaceFileIfUploadedAsync(
                    dto.HandbookFile,
                    course.HandbookFilePath,
                    "uploads/courses/handbooks",
                    env,
                    path =>
                        course.HandbookFilePath = path);

            uow.CourseService.Update(course);

            await uow.SaveAsync();

            var isAvailableNow =
                IsCourseAvailable(course);

            // Notify only when course changes
            // from unavailable to available.
            if (!wasAvailable &&
                isAvailableNow)
            {
                await NotifyStudentsCourseAvailableAsync(
                    course.Id);
            }

            return Ok(new
            {
                message =
                    "Course updated successfully.",

                courseId =
                    course.Id
            });
        }


        // =========================================
        // DELETE
        // =========================================

        [HttpDelete("delete/{id}")]
        public async Task<IActionResult> Delete(
            int id)
        {
            var email =
                User.Identity?.Name;

            if (string.IsNullOrWhiteSpace(email))
            {
                return Unauthorized(
                    new APIError(
                        401,
                        "User is not logged in."));
            }

            var trainer =
                await uow.UserService
                    .GetUserByEmailAsync(email);

            if (trainer == null)
            {
                return NotFound(
                    new APIError(
                        404,
                        "Logged-in trainer was not found."));
            }

            var course =
                await uow.CourseService
                    .GetByIdAsync(id);

            if (course == null)
            {
                return NotFound(
                    new APIError(
                        404,
                        "Course not found."));
            }

            if (course.TrainerId != trainer.Id)
            {
                return Unauthorized(
                    new APIError(
                        401,
                        "You are not allowed to delete this course."));
            }

            FileUploadHelper.DeleteOldFile(
                course.CourseImagePath,
                env);

            FileUploadHelper.DeleteOldFile(
                course.HandbookFilePath,
                env);

            uow.CourseService.Delete(course);

            await uow.SaveAsync();

            return Ok(new
            {
                message =
                    "Course deleted successfully."
            });
        }


        // =========================================
        // ADMIN ALL COURSES
        // =========================================

        [HttpGet("admin/all")]
        public async Task<IActionResult>
            GetAllCoursesForAdmin()
        {
            var courses =
                await uow.CourseService
                    .GetAllAsync();

            var result =
                courses.Select(c => new
                {
                    c.Id,
                    c.Title,
                    c.Category,
                    c.Description,
                    c.HandbookFilePath,
                    c.CourseImagePath,
                    c.TrainerId,

                    TrainerName =
                        c.Trainer != null
                            ? c.Trainer.Name
                            : "No Trainer",

                    c.IsPublished,
                    c.IsActive,
                    c.BatchStartDate,
                    c.BatchNumber,
                    c.BatchEndDate,
                    c.CertificateIncluded,
                    c.CreatedAt,

                    TotalStudents =
                        c.Enrollments == null
                            ? 0
                            : c.Enrollments.Count
                });

            return Ok(result);
        }


        // =========================================
        // ADMIN ACTIVE / INACTIVE
        // =========================================

        [HttpPut("admin/toggle-active/{id}")]
        public async Task<IActionResult>
            ToggleCourseActiveStatus(
                int id)
        {
            var course =
                await uow.CourseService
                    .GetByIdAsync(id);

            if (course == null)
            {
                return NotFound(
                    new APIError(
                        404,
                        "Course not found."));
            }

            var wasAvailable =
                IsCourseAvailable(course);

            course.IsActive =
                !course.IsActive;

            uow.CourseService.Update(course);

            await uow.SaveAsync();

            var isAvailableNow =
                IsCourseAvailable(course);

            if (!wasAvailable &&
                isAvailableNow)
            {
                await NotifyStudentsCourseAvailableAsync(
                    course.Id);
            }

            return Ok(new
            {
                message =
                    course.IsActive
                        ? "Course activated successfully."
                        : "Course deactivated successfully.",

                isActive =
                    course.IsActive
            });
        }


        // =========================================
        // COURSE DATE VALIDATION
        // =========================================

        private static string? ValidateCourseDates(
            CourseDto dto)
        {
            if (!dto.BatchEndDate.HasValue)
            {
                return null;
            }

            if (dto.BatchEndDate.Value.Date <=
                dto.BatchStartDate.Date)
            {
                return
                    "Batch end date must be after the batch start date.";
            }

            return null;
        }


        // =========================================
        // COURSE AVAILABILITY
        // =========================================

        private static bool IsCourseAvailable(
            Course course)
        {
            return
                course.IsActive &&
                course.IsPublished;
        }


        // =========================================
        // COURSE AVAILABLE NOTIFICATION
        // =========================================

        private async Task
            NotifyStudentsCourseAvailableAsync(
                int courseId)
        {
            try
            {
                var course =
                    await context.Courses
                        .AsNoTracking()
                        .FirstOrDefaultAsync(
                            x => x.Id == courseId);

                if (course == null ||
                    !IsCourseAvailable(course))
                {
                    return;
                }

                var enrollments =
                    await context.CourseEnrollments
                        .AsNoTracking()
                        .Include(x => x.Student)
                        .Where(x =>
                            x.CourseId == courseId &&
                            x.Status == "Active" &&
                            x.Student != null &&
                            x.Student.IsActive)
                        .ToListAsync();

                if (!enrollments.Any())
                {
                    return;
                }

                var studentIds =
                    enrollments
                        .Select(x => x.StudentId)
                        .Distinct()
                        .ToList();


                // =================================
                // IN-APP + SIGNALR
                // =================================

                try
                {
                    await uow.NotificationService
                        .CreateBulkAsync(
                            studentIds,
                            "Course Available",
                            $"The course \"{course.Title}\" is now available. You can access it from your courses.",
                            "Course",
                            "/Student/Courses");
                }
                catch (Exception ex)
                {
                    logger.LogError(
                        ex,
                        "Course available notification failed. CourseId: {CourseId}",
                        courseId);
                }


                // =================================
                // EMAIL
                // =================================

                foreach (var enrollment in enrollments)
                {
                    var student =
                        enrollment.Student;

                    if (student == null ||
                        string.IsNullOrWhiteSpace(
                            student.Email))
                    {
                        continue;
                    }

                    var studentName =
                        string.IsNullOrWhiteSpace(
                            student.Name)
                            ? student.Email
                            : student.Name;

                    try
                    {
                        await mailService
                            .SendCourseAvailableEmailAsync(
                                student.Email,
                                studentName,
                                course.Title);
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(
                            ex,
                            "Course available email failed. CourseId: {CourseId}, StudentId: {StudentId}",
                            courseId,
                            student.Id);
                    }
                }
            }
            catch (Exception ex)
            {
                // Course create/edit/publish should
                // remain successful even if the
                // notification process fails.
                logger.LogError(
                    ex,
                    "Course available notification process failed. CourseId: {CourseId}",
                    courseId);
            }
        }
    }
}