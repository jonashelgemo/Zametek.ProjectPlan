#!/usr/bin/env ruby
# Packs PNG files into one ICO file, each as a PNG entry (Windows Vista and later read these). ImageMagick writes each
# entry as an uncompressed bitmap, which makes the file three times larger.
#
#   ruby pkg/icon/make-ico.rb OUTPUT.ico INPUT.png...
output, *inputs = ARGV
abort "usage: #{$PROGRAM_NAME} OUTPUT.ico INPUT.png..." if output.nil? || inputs.empty?

images = inputs.map do |path|
  data = File.binread(path)
  abort "#{path}: not a PNG file" unless data.start_with?("\x89PNG".b)
  width, height = data[16, 8].unpack('NN')
  abort "#{path}: larger than 256 px" if width > 256 || height > 256
  [width, height, data]
end

offset = 6 + (16 * images.size)
directory = [0, 1, images.size].pack('vvv')
images.each do |width, height, data|
  # A size of 256 is written as 0.
  directory << [width % 256, height % 256, 0, 0, 1, 32, data.bytesize, offset].pack('CCCCvvVV')
  offset += data.bytesize
end
File.binwrite(output, directory + images.map(&:last).join)
