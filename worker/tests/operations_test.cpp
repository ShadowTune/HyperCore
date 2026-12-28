#include <gtest/gtest.h>
#include "operations.hpp"

static cv::Mat sample() { return cv::Mat(300, 600, CV_8UC3, cv::Scalar(10, 120, 200)); }

TEST(Operations, GrayscaleHasOneChannelAndSameSize) {
    const auto out = make_operation("grayscale")->apply(sample());
    EXPECT_EQ(out.channels(), 1);
    EXPECT_EQ(out.size(), sample().size());
}

TEST(Operations, ThumbnailKeepsShape) {
    EXPECT_EQ(make_operation("thumbnail")->apply(sample()).size(), cv::Size(200, 100));
}

TEST(Operations, FlatImageHasNoEdges) {
    EXPECT_EQ(cv::countNonZero(make_operation("edges")->apply(sample())), 0);
}

TEST(Operations, UnknownNameIsRejected) {
    EXPECT_THROW(make_operation("rm -rf"), std::invalid_argument);
}
