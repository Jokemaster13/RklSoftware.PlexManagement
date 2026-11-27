const path = require('path');
const MiniCssExtractPlugin = require('mini-css-extract-plugin');

module.exports = (env, argv) => {
  const development = argv?.mode === 'development';
  return {
    context: __dirname,
    entry: {
      site: './src/site.ts',
      dashboard: './src/pages/dashboard/index.tsx',
      activity: './src/pages/activityPopout/index.tsx',
      activityPage: './src/pages/activity/index.tsx',
      movies: './src/pages/movies/index.tsx',
      shows: './src/pages/shows/index.tsx',
      showDetail: './src/pages/showDetail/index.tsx',
      seasonDetail: './src/pages/seasonDetail/index.tsx',
      mediaDetail: './src/pages/mediaDetail/index.tsx',
      audit: './src/pages/audit/index.tsx'
    },
    output: {
      path: path.resolve(__dirname, '..', 'wwwroot', 'dist'),
      filename: '[name].js',
      publicPath: '/dist/',
      clean: true,
      assetModuleFilename: 'fonts/[name][ext]'
    },
    // source-map (not eval) so CSP script-src 'self' can run the bundles.
    devtool: development ? 'source-map' : false,
    resolve: {
      extensions: ['.tsx', '.ts', '.js']
    },
    module: {
      rules: [
        {
          test: /\.tsx?$/,
          use: 'ts-loader',
          exclude: /node_modules/
        },
        {
          test: /\.css$/,
          use: [MiniCssExtractPlugin.loader, 'css-loader']
        },
        {
          test: /\.(woff2?|ttf|eot)$/i,
          type: 'asset/resource'
        }
      ]
    },
    plugins: [
      new MiniCssExtractPlugin({ filename: '[name].css' })
    ],
    optimization: {
      runtimeChunk: 'single',
      splitChunks: {
        cacheGroups: {
          vendor: {
            test(module) {
              const resource = module.resource;
              if (!resource || !/[\\/]node_modules[\\/]/.test(resource)) {
                return false;
              }
              return !/\.css$/i.test(resource) && !/\.(woff2?|ttf|eot)(\?|$)/i.test(resource);
            },
            name: 'vendor',
            chunks: 'all'
          }
        }
      }
    }
  };
};
