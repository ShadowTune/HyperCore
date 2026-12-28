#pragma once
#include <memory>
#include <string>
#include <opencv2/core.hpp>

// Strategy: every operation has the same interface, so the worker treats them all alike.
class IImageOperation {
public:
    virtual ~IImageOperation() = default;
    virtual cv::Mat apply(const cv::Mat& input) const = 0;
};

// Factory: maps a name to an operation. Throws std::invalid_argument for unknown names.
std::unique_ptr<IImageOperation> make_operation(const std::string& name);
