$(document).ready(function () {

    loadStudentMyCourses();

});


function loadStudentMyCourses() {

    $.ajax({

        url: '/api/StudentDashboard',

        type: 'GET',


        success: function (data) {

            var courses =
                data.enrolledCourses || [];


            var currentCourses =
                courses.filter(
                    function (course) {

                        return (
                            course.lifecycleStatus === 'Upcoming' ||
                            course.lifecycleStatus === 'In Progress'
                        );

                    }
                );


            var completedCourses =
                courses.filter(
                    function (course) {

                        return (
                            course.lifecycleStatus === 'Completed'
                        );

                    }
                );


            renderCurrentCourses(
                currentCourses
            );


            renderCompletedCourses(
                completedCourses
            );
        },


        error: function (xhr) {

            var err =
                xhr.responseJSON;


            var msg =
                err?.errorMessage ||
                err?.message ||
                err?.title ||
                'My courses could not be loaded.';


            $('#studentCurrentCoursesContainer')
                .html(`

                    <div class="dashboard-panel">

                        <div class="text-danger">
                            ${encodeHtml(msg)}
                        </div>

                    </div>

                `);


            $('#studentCompletedCoursesContainer')
                .html(`

                    <div class="dashboard-panel">

                        <div class="text-danger">
                            ${encodeHtml(msg)}
                        </div>

                    </div>

                `);
        }
    });

}


// =========================================
// CURRENT COURSES
// =========================================

function renderCurrentCourses(courses) {

    var container =
        $('#studentCurrentCoursesContainer');


    container.empty();


    if (!courses ||
        courses.length === 0) {

        container.html(`

            <div class="dashboard-panel">

                <div class="text-center p-4">

                    <h4>
                        No current course
                    </h4>

                    <p class="dashboard-muted-small">
                        Browse available courses and enroll to start learning.
                    </p>

                    <a href="/Student/Courses/Enroll"
                       class="dashboard-btn dashboard-btn-outline">

                        Browse Courses

                    </a>

                </div>

            </div>

        `);


        return;
    }


    $.each(
        courses,
        function (index, course) {

            container.append(
                buildCourseCard(
                    course,
                    false
                )
            );

        }
    );

}


// =========================================
// COMPLETED COURSES
// =========================================

function renderCompletedCourses(courses) {

    var container =
        $('#studentCompletedCoursesContainer');


    container.empty();


    if (!courses ||
        courses.length === 0) {

        container.html(`

            <div class="dashboard-panel">

                <div class="text-center p-4">

                    <h4>
                        No completed courses yet
                    </h4>

                    <p class="dashboard-muted-small mb-0">
                        Courses will appear here after their batch ends.
                    </p>

                </div>

            </div>

        `);


        return;
    }


    $.each(
        courses,
        function (index, course) {

            container.append(
                buildCourseCard(
                    course,
                    true
                )
            );

        }
    );

}


// =========================================
// COURSE CARD
// =========================================

function buildCourseCard(
    course,
    isCompleted) {

    var imagePath =
        course.courseImagePath ||
        '/img/course/course-1.webp';


    var title =
        course.title ||
        'Untitled Course';


    var category =
        course.category ||
        'N/A';


    var trainerName =
        course.trainerName ||
        'No Trainer';


    var progress =
        course.progressPercentage || 0;


    var lifecycleStatus =
        course.lifecycleStatus ||
        'In Progress';


    var courseResult =
        course.courseResult ||
        'Incomplete';


    var displayLifecycleStatus =
        isCompleted
            ? 'Batch Ended'
            : lifecycleStatus;


    var dateText =
        'N/A';


    if (isCompleted) {

        if (course.batchEndDate) {

            dateText =
                formatDisplayDate(
                    course.batchEndDate
                );
        }

    }
    else {

        if (course.batchStartDate) {

            dateText =
                formatDisplayDate(
                    course.batchStartDate
                );
        }

    }


    var resultHtml =
        '';


    if (isCompleted) {

        resultHtml = `

            <div class="student-course-meta-item">

                <i class="bi bi-award"></i>

                <span>
                    Result: ${encodeHtml(courseResult)}
                </span>

            </div>

        `;

    }


    var card = `

        <a href="/Student/Courses/Details/${course.courseId}"
           class="student-course-card">

            <div class="student-course-image-wrap">

                <img src="${encodeHtml(imagePath)}"
                     alt="${encodeHtml(title)}"
                     class="student-course-image" />

                <span class="student-course-tag">
                    ${encodeHtml(category)}
                </span>

            </div>


            <div class="student-course-body">

                <h3 class="student-course-title">
                    ${encodeHtml(title)}
                </h3>


                <p class="student-course-author">
                    by ${encodeHtml(trainerName)}
                </p>


                <!--
                <div class="student-course-progress-top">

                    <span>
                        Progress
                    </span>

                    <span>
                        ${progress}%
                    </span>

                </div>


                <div class="student-course-progress">

                    <div class="student-course-progress-fill"
                         style="width: ${progress}%;">
                    </div>

                </div>
                -->


                <div class="student-course-meta">

                    <div class="student-course-meta-item">

                        <i class="bi bi-book"></i>

                        <span>
                            ${encodeHtml(displayLifecycleStatus)}
                        </span>

                    </div>


                    <div class="student-course-meta-item">

                        <i class="bi bi-clock"></i>

                        <span>
                            ${dateText}
                        </span>

                    </div>


                    ${resultHtml}

                </div>

            </div>

        </a>

    `;


    return card;

}


// =========================================
// DATE FORMAT
// =========================================

function formatDisplayDate(dateValue) {

    if (!dateValue) {

        return 'N/A';
    }


    var date =
        new Date(dateValue);


    return date.toLocaleDateString(
        'en-US',
        {
            month: 'short',
            day: '2-digit',
            year: 'numeric'
        }
    );

}


// =========================================
// HTML ENCODE
// =========================================

function encodeHtml(value) {

    return $('<div/>')
        .text(value || '')
        .html();

}