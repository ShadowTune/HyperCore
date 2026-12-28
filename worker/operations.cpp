#include "operations.hpp"

#include <algorithm>
#include <stdexcept>
#include <opencv2/imgproc.hpp>

namespace {

class Grayscale final : public IImageOperation {
public:
    cv::Mat apply(const cv::Mat& input) const override {
        cv::Mat output;
        cv::cvtColor(input, output, cv::COLOR_BGR2GRAY);
        return output;
    }
};

class Blur final : public IImageOperation {
public:
    cv::Mat apply(const cv::Mat& input) const override {
        cv::Mat output;
        cv::GaussianBlur(input, output, cv::Size(15, 15), 0);
        return output;
    }
};

// Canny edge detection works on brightness, so convert to grayscale first.
class Edges final : public IImageOperation {
public:
    cv::Mat apply(const cv::Mat& input) const override {
        cv::Mat output;
        cv::Canny(Grayscale{}.apply(input), output, 100, 200);
        return output;
    }
};

// Longest side becomes at most 200 px, keeping the shape. Never enlarges.
class Thumbnail final : public IImageOperation {
public:
    cv::Mat apply(const cv::Mat& input) const override {
        const double scale = std::min(1.0, 200.0 / std::max(input.cols, input.rows));
        const cv::Size size(std::max(1, cvRound(input.cols * scale)), std::max(1, cvRound(input.rows * scale)));
        cv::Mat output;
        cv::resize(input, output, size, 0, 0, cv::INTER_AREA);   // INTER_AREA is best for shrinking
        return output;
    }
};

}  // namespace

std::unique_ptr<IImageOperation> make_operation(const std::string& name) {
    if (name == "grayscale") return std::make_unique<Grayscale>();
    if (name == "blur") return std::make_unique<Blur>();
    if (name == "edges") return std::make_unique<Edges>();
    if (name == "thumbnail") return std::make_unique<Thumbnail>();
    throw std::invalid_argument("unknown operation: " + name);
}
