var RideNowAnimations = (function () {
    function prefersReducedMotion() {
        return window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    }

    function initPageAnimations() {
        if (prefersReducedMotion() || !window.gsap) {
            return;
        }

        if (window.ScrollTrigger) {
            gsap.registerPlugin(ScrollTrigger);
        }

        var heroElements = document.querySelectorAll(".gsap-hero-reveal");
        if (heroElements.length > 0) {
            gsap.fromTo(
                heroElements,
                { opacity: 0, y: 22 },
                {
                    opacity: 1,
                    y: 0,
                    duration: 0.65,
                    stagger: 0.1,
                    ease: "power2.out"
                }
            );
        }

        var revealSections = document.querySelectorAll(".gsap-scroll-reveal");
        for (var i = 0; i < revealSections.length; i++) {
            var section = revealSections[i];
            gsap.fromTo(
                section,
                { opacity: 0, y: 24 },
                {
                    opacity: 1,
                    y: 0,
                    duration: 0.55,
                    ease: "power2.out",
                    scrollTrigger: window.ScrollTrigger
                        ? {
                            trigger: section,
                            start: "top 88%",
                            toggleActions: "play none none none"
                        }
                        : undefined
                }
            );
        }
    }

    function animateStepTransition(targetelement) {
        if (!targetelement || prefersReducedMotion() || !window.gsap) {
            return;
        }
        gsap.fromTo(
            targetelement,
            { opacity: 0, y: 14 },
            { opacity: 1, y: 0, duration: 0.32, ease: "power2.out" }
        );
    }

    function animateCountUp(elementid, endvalue, options) {
        var el = document.getElementById(elementid);
        if (!el) {
            return;
        }

        var numericVal = Number(endvalue);
        if (isNaN(numericVal)) {
            numericVal = 0;
        }

        var opts = options || {};
        if (prefersReducedMotion() || !window.countUp || !window.countUp.CountUp) {
            var formatted = opts.prefix ? opts.prefix + numericVal.toLocaleString("en-IN") : numericVal.toLocaleString("en-IN");
            if (opts.suffix) {
                formatted += opts.suffix;
            }
            el.textContent = formatted;
            return;
        }

        var counter = new window.countUp.CountUp(elementid, numericVal, {
            duration: 1.4,
            useEasing: true,
            useGrouping: true,
            decimalPlaces: opts.decimals || 0,
            prefix: opts.prefix || "",
            suffix: opts.suffix || ""
        });

        if (!counter.error) {
            counter.start();
        } else {
            el.textContent = String(numericVal);
        }
    }

    $(function () {
        initPageAnimations();
    });

    return {
        prefersReducedMotion: prefersReducedMotion,
        initPageAnimations: initPageAnimations,
        animateStepTransition: animateStepTransition,
        animateCountUp: animateCountUp
    };
})();