$(document).ready(function () {

    var courseId = $('#courseId').val();
    var isEdit = courseId && courseId !== '';

    setupDateFields();

    loadTrainers(function () {

        if (isEdit) {
            setupEditMode();
            loadCourse(courseId);
        }
    });

    $('#courseCreateForm').on('submit', function (e) {

        e.preventDefault();

        saveCourse(courseId, isEdit);
    });
});


function setupEditMode() {

    $('#pageTitle').text('Edit Course');
    $('#pageSub').text('Update the course details.');
    $('#saveCourseBtn').text('Update Course');
}


// =========================================
// COURSE DATE + DURATION
// =========================================

function setupDateFields() {

    $('#batchStartDate').on('change', function () {

        setEndDateMinimum();
        calculateDuration();
    });


    $('#batchEndDate').on('change', function () {

        calculateDuration();
    });


    setEndDateMinimum();
}


function setEndDateMinimum() {

    var startDateValue =
        $('#batchStartDate').val();

    var endDateInput =
        $('#batchEndDate');


    if (!startDateValue) {

        endDateInput.removeAttr('min');

        $('#durationText').val('');

        return;
    }


    // End date must be at least
    // one day AFTER start date.
    var minimumEndDate =
        addDays(
            startDateValue,
            1
        );


    // Browser calendar automatically
    // disables all dates before this.
    endDateInput.attr(
        'min',
        minimumEndDate
    );


    var currentEndDate =
        endDateInput.val();


    // If admin changes Start Date and
    // existing End Date becomes invalid,
    // quietly clear it.
    if (currentEndDate &&
        currentEndDate < minimumEndDate) {

        endDateInput.val('');

        $('#durationText').val('');
    }
}


function calculateDuration() {

    var startDateValue =
        $('#batchStartDate').val();

    var endDateValue =
        $('#batchEndDate').val();


    if (!startDateValue ||
        !endDateValue) {

        $('#durationText').val('');

        return;
    }


    var startDate =
        parseDate(startDateValue);

    var endDate =
        parseDate(endDateValue);


    if (endDate <= startDate) {

        $('#durationText').val('');

        return;
    }


    var duration =
        getDurationText(
            startDate,
            endDate
        );


    $('#durationText').val(
        duration
    );
}


function getDurationText(
    startDate,
    endDate) {

    var months = 0;

    var currentDate =
        new Date(
            startDate.getFullYear(),
            startDate.getMonth(),
            startDate.getDate()
        );

    while (true) {

        var nextMonth =
            addCalendarMonths(
                currentDate,
                1
            );

        if (nextMonth <= endDate) {

            months++;
            currentDate = nextMonth;
        }
        else {

            break;
        }
    }

    var remainingDays =
        getDifferenceInDays(
            currentDate,
            endDate
        );

    // Exact full month(s)
    if (months > 0 &&
        remainingDays === 0) {

        return months +
            (months === 1
                ? ' Month'
                : ' Months');
    }

    // 1 Month = 4 Weeks
    var weeks =
        months * 4;

    // Extra complete weeks from remaining days
    weeks +=
        Math.floor(
            remainingDays / 7
        );

    if (weeks < 1) {
        weeks = 1;
    }

    return weeks +
        (weeks === 1
            ? ' Week'
            : ' Weeks');
}


function parseDate(dateValue) {

    var parts =
        dateValue.split('-');


    return new Date(
        parseInt(parts[0]),
        parseInt(parts[1]) - 1,
        parseInt(parts[2])
    );
}


function addDays(
    dateValue,
    numberOfDays) {

    var date =
        parseDate(dateValue);


    date.setDate(
        date.getDate() +
        numberOfDays
    );


    return formatDateForInput(
        date
    );
}


function addCalendarMonths(
    date,
    monthsToAdd) {

    var year =
        date.getFullYear();

    var month =
        date.getMonth();

    var day =
        date.getDate();


    var targetDate =
        new Date(
            year,
            month + monthsToAdd,
            1
        );


    var lastDayOfTargetMonth =
        new Date(
            targetDate.getFullYear(),
            targetDate.getMonth() + 1,
            0
        ).getDate();


    targetDate.setDate(
        Math.min(
            day,
            lastDayOfTargetMonth
        )
    );


    return targetDate;
}


function addCalendarYears(
    date,
    yearsToAdd) {

    var year =
        date.getFullYear() +
        yearsToAdd;

    var month =
        date.getMonth();

    var day =
        date.getDate();


    var targetDate =
        new Date(
            year,
            month,
            1
        );


    var lastDayOfTargetMonth =
        new Date(
            year,
            month + 1,
            0
        ).getDate();


    targetDate.setDate(
        Math.min(
            day,
            lastDayOfTargetMonth
        )
    );


    return targetDate;
}


function getDifferenceInDays(
    firstDate,
    secondDate) {

    var first =
        Date.UTC(
            firstDate.getFullYear(),
            firstDate.getMonth(),
            firstDate.getDate()
        );

    var second =
        Date.UTC(
            secondDate.getFullYear(),
            secondDate.getMonth(),
            secondDate.getDate()
        );


    return Math.round(
        (second - first) /
        (1000 * 60 * 60 * 24)
    );
}


function formatDateForInput(date) {

    var year =
        date.getFullYear();

    var month =
        String(
            date.getMonth() + 1
        ).padStart(2, '0');

    var day =
        String(
            date.getDate()
        ).padStart(2, '0');


    return year +
        '-' +
        month +
        '-' +
        day;
}


// =========================================
// SAVE COURSE
// =========================================

function saveCourse(
    courseId,
    isEdit) {

    var btn =
        $('#saveCourseBtn');

    var formData =
        buildCourseFormData();


    setButtonLoading(
        btn,
        isEdit
    );


    $.ajax({

        url:
            isEdit
                ? '/api/Course/edit/' + courseId
                : '/api/Course/create',

        type:
            isEdit
                ? 'PUT'
                : 'POST',

        data:
            formData,

        processData:
            false,

        contentType:
            false,


        success: function (response) {

            sessionStorage.setItem(
                'successMessage',
                response.message ||
                'Course saved successfully.'
            );


            window.location.href =
                $('#redirectUrl').val() ||
                '/Admin/Courses/Index';
        },


        error: function (xhr) {

            showError(
                getErrorMessage(xhr)
            );
        },


        complete: function () {

            resetButton(
                btn,
                isEdit
            );
        }
    });
}


// =========================================
// FORM DATA
// =========================================

function buildCourseFormData() {

    var formData =
        new FormData();


    formData.append(
        'title',
        $('#title').val()
    );


    formData.append(
        'category',
        $('#category').val()
    );


    formData.append(
        'description',
        $('#description').val()
    );


    formData.append(
        'batchNumber',
        $('#batchNumber').val()
    );


    formData.append(
        'durationText',
        $('#durationText').val()
    );


    formData.append(
        'batchStartDate',
        $('#batchStartDate').val()
    );


    formData.append(
        'batchEndDate',
        $('#batchEndDate').val()
    );


    formData.append(
        'certificateIncluded',
        $('#certificateIncluded').val()
    );


    formData.append(
        'status',
        $('#status').val()
    );


    formData.append(
        'trainerId',
        $('#trainerId').val()
    );


    appendFileIfSelected(
        formData,
        'imageFile'
    );


    appendFileIfSelected(
        formData,
        'handbookFile'
    );


    return formData;
}


function appendFileIfSelected(
    formData,
    inputId) {

    var input =
        $('#' + inputId)[0];


    if (input &&
        input.files &&
        input.files[0]) {

        formData.append(
            inputId,
            input.files[0]
        );
    }
}


// =========================================
// LOAD COURSE
// =========================================

function loadCourse(courseId) {

    $.ajax({

        url:
            '/api/Course/' +
            courseId,

        type:
            'GET',


        success: function (course) {

            populateCourseForm(
                course
            );
        },


        error: function (xhr) {

            showError(
                getErrorMessage(xhr)
            );
        }
    });
}


function populateCourseForm(course) {

    $('#title').val(
        course.title
    );


    $('#category').val(
        course.category
    );


    $('#description').val(
        course.description
    );


    $('#batchNumber').val(
        course.batchNumber
    );


    $('#batchStartDate').val(
        formatDate(
            course.batchStartDate
        )
    );


    $('#batchEndDate').val(
        formatDate(
            course.batchEndDate
        )
    );


    $('#certificateIncluded').val(
        course.certificateIncluded
            ? 'true'
            : 'false'
    );


    $('#status').val(
        course.isPublished
            ? 'Active'
            : 'Draft'
    );


    $('#trainerId').val(
        course.trainerId
    );


    // Apply calendar minimum after
    // loading existing course.
    setEndDateMinimum();


    // Automatically recalculate duration
    // from existing dates.
    calculateDuration();


    if (course.courseImagePath) {

        $('#imagePreview')
            .attr(
                'src',
                course.courseImagePath
            )
            .show();


        $('#uploadPlaceholder')
            .hide();
    }


    if (course.handbookFilePath) {

        $('#handbookFileName')
            .text(
                getFileNameFromPath(
                    course.handbookFilePath
                )
            );
    }
}


// =========================================
// TRAINERS
// =========================================

function loadTrainers(callback) {

    $.ajax({

        url:
            '/api/User/trainers',

        type:
            'GET',


        success: function (trainers) {

            var dropdown =
                $('#trainerId');


            dropdown.empty();


            dropdown.append(
                '<option value="">Select trainer</option>'
            );


            $.each(
                trainers,
                function (
                    index,
                    trainer) {

                    dropdown.append(
                        '<option value="' +
                        trainer.id +
                        '">' +
                        escapeHtml(
                            trainer.name
                        ) +
                        '</option>'
                    );
                }
            );


            if (callback) {

                callback();
            }
        },


        error: function () {

            showError(
                'Failed to load trainers.'
            );
        }
    });
}


// =========================================
// HELPERS
// =========================================

function formatDate(dateValue) {

    if (!dateValue) {

        return '';
    }


    return dateValue.substring(
        0,
        10
    );
}


function getFileNameFromPath(
    filePath) {

    return filePath
        .split('/')
        .pop();
}


function setButtonLoading(
    btn,
    isEdit) {

    btn
        .prop(
            'disabled',
            true
        )
        .text(
            isEdit
                ? 'Updating...'
                : 'Saving...'
        );
}


function resetButton(
    btn,
    isEdit) {

    btn
        .prop(
            'disabled',
            false
        )
        .text(
            isEdit
                ? 'Update Course'
                : 'Save Course'
        );
}


function getErrorMessage(xhr) {

    var err =
        xhr.responseJSON;


    if (!err) {

        return 'Something went wrong. Please try again.';
    }


    if (err.errors) {

        var messages = [];


        Object.keys(
            err.errors
        ).forEach(
            function (key) {

                var fieldErrors =
                    err.errors[key];


                if (Array.isArray(
                    fieldErrors)) {

                    fieldErrors.forEach(
                        function (item) {

                            messages.push(
                                item
                            );
                        }
                    );
                }
            }
        );


        if (messages.length > 0) {

            return messages.join(' ');
        }
    }


    return err.errorMessage ||
        err.message ||
        err.title ||
        'Something went wrong. Please try again.';
}


function showError(message) {

    $('.error-box')
        .empty()
        .append(
            $('<div>')
                .text(
                    message ||
                    'Something went wrong. Please try again.'
                )
        );
}


function escapeHtml(value) {

    return String(
        value ?? ''
    )
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#039;');
}


// =========================================
// IMAGE
// =========================================

function previewAdminImage(event) {

    const input =
        event.target;


    const preview =
        document.getElementById(
            'imagePreview'
        );


    const placeholder =
        document.getElementById(
            'uploadPlaceholder'
        );


    if (input.files &&
        input.files[0]) {

        const reader =
            new FileReader();


        reader.onload =
            function (e) {

                preview.src =
                    e.target.result;


                preview.style.display =
                    'block';


                if (placeholder) {

                    placeholder
                        .style
                        .display =
                        'none';
                }
            };


        reader.readAsDataURL(
            input.files[0]
        );
    }
}


// =========================================
// HANDBOOK
// =========================================

function showHandbookFileName(event) {

    const input =
        event.target;


    const fileNameText =
        document.getElementById(
            'handbookFileName'
        );


    if (input.files &&
        input.files[0]) {

        fileNameText.textContent =
            input.files[0].name;
    }
    else {

        fileNameText.textContent =
            'Choose PDF / document file';
    }
}